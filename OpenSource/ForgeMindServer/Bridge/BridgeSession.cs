// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using ForgeMind.Scan.Abstractions;
using ForgeMindServer.Abstractions;

using System.Collections.Concurrent;
using System.Management;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Text.Json;
using ForgeMindServer.Compat;

namespace ForgeMindServer.Bridge;

/// <summary>
/// One authenticated companion connection. Owns the TCP socket, performs the
/// auth + handshake exchange, then runs the read loop: responses complete
/// pending requests, requests are routed to the host handler, events are
/// forwarded to the server.
/// </summary>
public sealed class BridgeSession : IDisposable
{
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly string _expectedToken;
    private readonly string _aesKey;
    private readonly string[] _requestTokens;
    private readonly Random _rng = new();
    private readonly ILogger _logger = LogManager.Instance.GetLogger<BridgeSession>();
    private readonly ConcurrentDictionary<string, TaskCompletionSource<BridgeMessage>> _pending = new();
    private CancellationTokenSource? _cts;

    /// <summary>Absolute .uproject path reported by the companion.</summary>
    public string ProjectFile { get; private set; } = "";

    /// <summary>Engine version reported by the companion (e.g. "5.6.1").</summary>
    public string EngineVersion { get; private set; } = "";

    /// <summary>Editor process id reported by the companion.</summary>
    public int EditorPid { get; private set; }

    /// <summary>Command names the companion accepts (dynamic action registry).</summary>
    public string[] Commands { get; private set; } = [];

    public bool IsReady { get; private set; }

    public DateTime LastReceivedUtc { get; private set; } = DateTime.UtcNow;

    public BridgeSession(TcpClient client, string expectedToken, string aesKey, string[] requestTokens)
    {
        _client = client;
        _stream = client.GetStream();
        _expectedToken = expectedToken;
        _aesKey = aesKey;
        _requestTokens = requestTokens;
    }

    /// <summary>
    /// Performs auth + handshake, then runs the read loop until the
    /// connection drops. Returns when the session is over.
    /// </summary>
    public async Task RunAsync(Func<BridgeSession, BridgeMessage, Task> onRequest,
        Action<BridgeSession, BridgeMessage> onEvent, CancellationToken hostStopping)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(hostStopping);
        CancellationToken ct = _cts.Token;

        try
        {
            // 1. Auth — the very first frame must carry the session token
            BridgeMessage? auth = await ReadWithTimeoutAsync(TimeSpan.FromSeconds(10), ct);
            if (auth == null || auth.Type != BridgeMessageType.Request || auth.Name != "auth" ||
                auth.Payload?.GetProperty("token").GetString() != _expectedToken)
            {
                _logger.Warn(null, "[Bridge] Rejecting connection: bad or missing auth");
                return;
            }

            // 2. Handshake — companion reports identity and supported commands
            BridgeMessage? handshake = await ReadWithTimeoutAsync(TimeSpan.FromSeconds(10), ct);
            if (handshake == null || handshake.Type != BridgeMessageType.Request || handshake.Name != "handshake")
            {
                _logger.Warn(null, "[Bridge] Rejecting connection: handshake expected");
                return;
            }

            JsonElement payload = handshake.Payload ?? default;
            ProjectFile = payload.TryGetProperty("projectFile", out JsonElement pf) ? pf.GetString() ?? "" : "";
            EngineVersion = payload.TryGetProperty("engineVersion", out JsonElement ev) ? ev.GetString() ?? "" : "";
            EditorPid = payload.TryGetProperty("pid", out JsonElement pid) && pid.TryGetInt32(out int pidValue) ? pidValue : 0;

            // The companion reports FPaths::GetProjectFilePath(), which is relative to the
            // editor process working directory. Store the absolute path instead so every
            // consumer (project lookup, scan queue, UAT/build tools) sees a stable path.
            ProjectFile = ResolveAbsoluteProjectPath(ProjectFile, EditorPid);
            Commands = payload.TryGetProperty("commands", out JsonElement commands) && commands.ValueKind == JsonValueKind.Array
                ? commands.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToArray()
                : [];

            await SendAsync(BridgeMessage.NewResponse(handshake.Id ?? "", "handshake", new { ready = true }), ct);
            IsReady = true;
            _logger.Info(null, "[Bridge] Companion connected: {0} (engine {1}, pid {2}, commands: {3})",
                ProjectFile, EngineVersion, EditorPid, string.Join(",", Commands));

            // Upon session establishment, enqueue the project path for scanning (idempotent, processed asynchronously on a dedicated thread).
            // Scan commands can only go through the queue; no layer triggers scanning directly (see ScanIndexStore.EnqueueScan).
            if (!string.IsNullOrWhiteSpace(ProjectFile))
                ScanDataProvider.Current.EnqueueScan(ProjectFile);

            // 3. Message loop
            while (!ct.IsCancellationRequested)
            {
                BridgeMessage? message = await FrameCodec.ReadFrameAsync(_stream, ct);
                if (message == null)
                    break;

                LastReceivedUtc = DateTime.UtcNow;
                switch (message.Type)
                {
                    case BridgeMessageType.Response when message.Id != null:
                        if (_pending.TryRemove(message.Id, out TaskCompletionSource<BridgeMessage>? tcs))
                            tcs.TrySetResult(message);
                        break;
                    case BridgeMessageType.Request:
                        await onRequest(this, message);
                        break;
                    case BridgeMessageType.Event:
                        onEvent(this, message);
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Host shutting down — normal
        }
        catch (Exception ex)
        {
            _logger.Debug(null, "[Bridge] Session ended: {0}", ex.Message);
        }
        finally
        {
            IsReady = false;
            foreach (TaskCompletionSource<BridgeMessage> tcs in _pending.Values)
                tcs.TrySetCanceled();
            _logger.Info(null, "[Bridge] Companion disconnected: {0}", ProjectFile);
        }
    }

    /// <summary>
    /// Sends a request and awaits the matching response.
    /// <para>Every await here drops the calling context (<c>ConfigureAwait(false)</c>) on purpose:
    /// the tools above are synchronous, so a caller reaches this method through
    /// <c>GetAwaiter().GetResult()</c> and parks its own thread until the answer comes back. If the
    /// continuation were posted to that thread — which is what a captured context does, and the demo
    /// window runs on a UI thread — the companion could answer perfectly and the caller would still
    /// never wake: the reply completes the task, the resumption waits behind the thread that waits
    /// for the reply. Only the completion path matters here, so no path may depend on the caller's
    /// thread being free.</para>
    /// </summary>
    public async Task<BridgeMessage> CallAsync(string name, JsonElement? payload, TimeSpan timeout)
    {
        if (!IsReady)
            throw new InvalidOperationException("Session is not ready");

        string id = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<BridgeMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;

        try
        {
            BridgeMessage request = BridgeMessage.NewRequest(id, name);
            request.Payload = payload;
            // Attach a random request token from the pre-generated set.
            // The UE bridge validates this token and rejects unknown ones.
            if (_requestTokens.Length > 0)
                request.RequestToken = _requestTokens[_rng.Next(_requestTokens.Length)];
            await SendAsync(request, _cts?.Token ?? CancellationToken.None).ConfigureAwait(false);

            using var timeoutCts = new CancellationTokenSource(timeout);
            Task completed = await Task.WhenAny(tcs.Task, Task.Delay(Timeout.Infinite, timeoutCts.Token))
                .ConfigureAwait(false);
            if (completed != tcs.Task)
                throw new TimeoutException($"Bridge request '{name}' timed out after {timeout.TotalSeconds:0}s");

            return await tcs.Task.ConfigureAwait(false);
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    /// <summary>Sends a frame; writes are serialized to keep frames intact.</summary>
    public async Task SendAsync(BridgeMessage message, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await FrameCodec.WriteFrameAsync(_stream, message, ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>Reads one frame or fails after the given timeout (handshake guard).</summary>
    private async Task<BridgeMessage?> ReadWithTimeoutAsync(TimeSpan timeout, CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);
        return await FrameCodec.ReadFrameAsync(_stream, timeoutCts.Token);
    }

    /// <summary>
    /// Resolves the companion-reported project path to an absolute path. The companion
    /// reports FPaths::GetProjectFilePath(), which is relative to the editor process
    /// working directory, so Path.GetFullPath on the host would resolve against the
    /// wrong base. The editor command line carries the .uproject as an absolute path,
    /// which is authoritative; fall back to the reported value when it cannot be read.
    /// </summary>
    private string ResolveAbsoluteProjectPath(string reported, int editorPid)
    {
        if (string.IsNullOrWhiteSpace(reported))
            return reported;

        if (Path.IsPathRooted(reported))
            return Path.GetFullPath(reported);

        if (editorPid <= 0 || !OperatingSystem.IsWindows())
            return reported;

        string? executablePath = null;
        try
        {
            using var searcher = new ManagementObjectSearcher(
                $"SELECT CommandLine, ExecutablePath FROM Win32_Process WHERE ProcessId = {editorPid}");
            foreach (ManagementObject obj in searcher.Get())
            {
                executablePath = obj["ExecutablePath"]?.ToString();
                string? commandLine = obj["CommandLine"]?.ToString();
                if (string.IsNullOrEmpty(commandLine))
                    continue;

                // Editor mode passes the .uproject absolute path as a quoted argument.
                foreach (Match match in Regex.Matches(commandLine, "\"([^\"]+\\.uproject)\"", RegexOptions.IgnoreCase))
                {
                    string candidate = match.Groups[1].Value;
                    if (File.Exists(candidate))
                        return Path.GetFullPath(candidate);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warn(null, "[Bridge] Could not read editor process info for PID {0}: {1}",
                editorPid, ex.Message);
        }

        // Fallback: the reported path is relative to the editor process working directory,
        // which the launcher sets to the engine installation root. Derive that root from
        // UnrealEditor.exe's location (<Engine>/Engine/Binaries/Win64) and resolve there.
        if (!string.IsNullOrEmpty(executablePath))
        {
            try
            {
                var exe = new FileInfo(executablePath);
                DirectoryInfo? engineRoot = exe.Directory?.Parent?.Parent?.Parent;
                if (engineRoot != null)
                {
                    string resolved = Path.GetFullPath(reported, engineRoot.FullName);
                    if (File.Exists(resolved))
                        return resolved;
                }
            }
            catch (Exception ex)
            {
                _logger.Warn(null, "[Bridge] Could not resolve project path from editor executable '{0}': {1}",
                    executablePath, ex.Message);
            }
        }

        _logger.Warn(null, "[Bridge] Could not resolve an absolute project path for PID {0}; keeping reported path '{1}'",
            editorPid, reported);
        return reported;
    }

    public void Dispose()
    {
        _cts?.Cancel();
        try { _client.Dispose(); } catch { /* already gone */ }
        _writeLock.Dispose();
    }
}
