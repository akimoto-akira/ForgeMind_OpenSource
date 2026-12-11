// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Diagnostics;
using System.Text;
using ForgeMindServer;
using ForgeMindServer.Bridge;
using ForgeMindServer.Compat;
using ForgeMindServer.Engine;
using ForgeMindServer.Plugins;

namespace ForgeMind.OfflineEngineKit;

/// <summary>
/// Unreal Automation Tool (UAT) launcher.
/// <para>The caller supplies only the UAT command name and its extra arguments.
/// The host resolves the project from the live editor session, derives the engine
/// installation from that project's EngineAssociation, locates the engine's
/// <c>RunUAT.bat</c>, and appends <c>-project="&lt;absolute .uproject&gt;"</c>
/// automatically. Callers never need to know the engine installation path or
/// assemble the project argument themselves.</para>
/// <para>Runs <c>RunUAT.bat &lt;command&gt; -project="..." &lt;arguments&gt;</c> and
/// blocks until the process exits; the host's MCP layer moves slow tools into
/// the long-task background automatically. The result reports
/// <c>started</c> together with the exit code, elapsed time and the captured
/// output, so a command that UAT rejects is a failure rather than a silent pass.</para>
/// </summary>
public sealed class RunUatTool : ITool
{
    private readonly ServerPermissionChecker _permChecker;
    private readonly IEditorBridge _editorBridge;

    internal RunUatTool(ServerPermissionChecker permChecker, IEditorBridge editorBridge)
    {
        _permChecker = permChecker;
        _editorBridge = editorBridge;
    }

    /// <summary>Engine-agnostic tool name.</summary>
    public string Name => "run_uat";

    /// <summary>Maximum output lines echoed back on failure.</summary>
    private const int MaxErrorLines = 30;

    public string Description =>
        "Run a Unreal Automation Tool (UAT) command against the project open in the editor. " +
        "Parameters: 'command' (UAT command name, e.g. BuildCookRun, required), " +
        "'arguments' (additional UAT arguments, optional). " +
        "The host resolves the project and engine from the live editor session and appends " +
        "the -project argument; callers must not supply it. NOTE: this runs for minutes " +
        "(BuildCookRun can take tens of minutes).";

    public string GetDisplayName() => "Run UAT";

    public Dictionary<string, object> GetParameterSchema()
    {
        return new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["command"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "UAT command name (e.g. BuildCookRun)"
                },
                ["arguments"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Additional UAT arguments; do not include -project"
                }
            },
            ["required"] = new[] { "command" }
        };
    }

    public ToolResult Execute(Guid callerId, Dictionary<string, object> parameters)
    {
        string? permError = _permChecker.RequirePermission(Name);
        if (permError != null)
            return ToolResult.Failed(permError);

        if (!OperatingSystem.IsWindows())
            return ToolResult.Failed("Running UAT is only supported on Windows");

        if (!parameters.TryGetValue("command", out object? commandObj) ||
            string.IsNullOrWhiteSpace(commandObj?.ToString()))
        {
            return ToolResult.Failed("Missing 'command' parameter");
        }

        string command = commandObj.ToString()!.Trim();
        string extraArguments = parameters.TryGetValue("arguments", out object? argsObj)
            ? argsObj?.ToString()?.Trim() ?? ""
            : "";
        if (extraArguments.Contains("-project", StringComparison.OrdinalIgnoreCase))
        {
            return ToolResult.Failed(
                "The 'arguments' parameter must not contain -project; the host appends it from the live editor session");
        }

        // 1. Resolve the project from the connected editor session — the caller does not
        // supply a path, so there is no way to point UAT at a different project.
        BridgeSession[] sessions = _editorBridge.GetSessions();
        BridgeSession? session = sessions.FirstOrDefault(s => s.IsReady && !string.IsNullOrWhiteSpace(s.ProjectFile));
        if (session == null)
        {
            return ToolResult.Failed(
                "No ready editor session with a project is connected - open the project in the editor before running UAT");
        }

        string projectFile = session.ProjectFile;
        FileInfo? projectInfo;
        try { projectInfo = new FileInfo(projectFile); }
        catch (Exception ex) { return ToolResult.Failed($"Invalid project path '{projectFile}': {ex.Message}"); }
        if (projectInfo == null || !projectInfo.Exists)
            return ToolResult.Failed($"Project file does not exist: {projectFile}");

        // 2. Resolve the engine installation from the project's EngineAssociation.
        string engineAssociation = ProjectTool.GetEngineAssociation(projectInfo.Directory!) ?? "";
        UnrealEngineInstallInfo? engine = EngineTool.FindUnrealEngine(engineAssociation);
        if (engine == null)
        {
            return ToolResult.Failed(
                $"Could not resolve the engine for association '{engineAssociation}' - cannot run UAT");
        }

        // 3. Locate RunUAT.bat in the resolved engine.
        string runUatBat = Path.Combine(engine.Value.InstallLocation, "Engine", "Build", "BatchFiles", "RunUAT.bat");
        if (!File.Exists(runUatBat))
            return ToolResult.Failed($"RunUAT.bat not found: {runUatBat}");

        // 4. Assemble the command line. -project is host-owned so the caller cannot
        // accidentally point UAT at a project that does not match the live editor.
        string arguments = $"{command} -project=\"{projectInfo.FullName}\"";
        if (!string.IsNullOrEmpty(extraArguments))
            arguments += " " + extraArguments;

        var startInfo = new ProcessStartInfo
        {
            FileName = $"\"{runUatBat}\"",
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var process = Process.Start(startInfo);
            if (process == null)
                return ToolResult.Failed("Failed to start RunUAT.bat");

            // No tool-level timeout: the host's MCP layer detects a slow tool and
            // moves it into the long-task background automatically. Waiting here
            // without a deadline lets UAT run to completion unmolested.
            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
            Task<string> stderrTask = process.StandardError.ReadToEndAsync();
            process.WaitForExit();

            string stdout = stdoutTask.GetAwaiter().GetResult();
            string stderr = stderrTask.GetAwaiter().GetResult();
            stopwatch.Stop();

            var data = new
            {
                started = true,
                command,
                projectFile,
                engineAssociation,
                runUatBat,
                exitCode = process.ExitCode,
                elapsedSeconds = Math.Round(stopwatch.Elapsed.TotalSeconds),
                stdErrorMessage = stderr
            };

            if (process.ExitCode != 0)
            {
                string errors = ExtractErrorLines(stdout, stderr);
                return ToolResult.Failed(
                    $"UAT command '{command}' failed with exit code {process.ExitCode} " +
                    $"after {stopwatch.Elapsed.TotalMinutes:0.#} min.\n{errors}", data);
            }

            return ToolResult.Successful(
                $"UAT command '{command}' completed with exit code {process.ExitCode} " +
                $"in {stopwatch.Elapsed.TotalMinutes:0.#} min", data);
        }
        catch (Exception ex)
        {
            return ToolResult.Failed($"UAT command '{command}' failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Collects UAT error lines so the caller can tell a rejected command from a
    /// successful launch; capped to keep the tool result small.
    /// </summary>
    private static string ExtractErrorLines(string stdout, string stderr)
    {
        var errors = new List<string>();
        foreach (string rawLine in (stdout + "\n" + stderr).Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
                continue;
            if (line.Contains(" error ", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Error:", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(line);
            }
        }

        if (errors.Count == 0)
            return "(no error lines captured - see the UAT output above)";

        var builder = new StringBuilder();
        if (errors.Count > MaxErrorLines)
        {
            builder.AppendLine($"({errors.Count - MaxErrorLines} earlier error line(s) omitted)");
            errors = errors.Skip(errors.Count - MaxErrorLines).ToList();
        }
        foreach (string error in errors)
            builder.AppendLine(error);
        return builder.ToString().TrimEnd();
    }
}
