// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Linq;
using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 155 - PIE New Process and Launcher (UE 5.0)
// Covers the toolbar Play menu modes "Standalone Game" and "Quick Launch".
// Both are expressed through set_pie mode only. The launcher mode may fail when
// no device is registered; that failure is a valid FAIL signal and must not be
// swallowed.
//
// NOTE: UE 5.0 cannot programmatically stop standalone processes via any API.
// This test allows multiple standalone processes to coexist and manually terminates
// them at the end via OS-level process enumeration.
// [VISUAL-PASS] 2026-12-03 no IR to diff; PIE process launch modes checked visually in editor
// =========================================================================

public sealed class BasicOps_PIE_NewProcessLauncher : ITestCase
{
    public string Name => "PIE New Process and Launcher (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 155;

    public async Task Run(TestContext ctx)
    {
        // Get editor PID for final cleanup
        var statusResult = EditorCall(ctx, "get_status", new { });
        if (!TryGetInt(statusResult, "pid", out int editorPid))
        {
            ctx.AssertTrue(false, "Failed to get editor PID from get_status");
            return;
        }
        
        var standaloneStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "standaloneGame",
        });
        StepOk(ctx, standaloneStart, "requested", "set_pie start standaloneGame");
        await Task.Delay(TimeSpan.FromSeconds(100));
        ctx.AssertTrue(GetStr(standaloneStart, "mode") == "standaloneGame",
            "set_pie start -> mode echo must be standaloneGame");

        // Note: Stop is not supported for standalone processes in UE 5.0
        // We skip the stop verification and just start the next process
        ctx.Logger.Info(null, "Skipping stop for standaloneGame (not supported in UE 5.0)");
        await Task.Delay(TimeSpan.FromSeconds(2));
        TerminateChildProcesses(ctx, editorPid);
        await Task.Delay(TimeSpan.FromSeconds(2));
        var launcherStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "quickLaunch",
        });
        StepOk(ctx, launcherStart, "requested", "set_pie start quickLaunch");
        ctx.AssertTrue(GetStr(launcherStart, "mode") == "quickLaunch",
            "set_pie start -> mode echo must be quickLaunch");
        await Task.Delay(TimeSpan.FromSeconds(10));
        
        // Note: Stop is not supported for standalone processes in UE 5.0
        ctx.Logger.Info(null, "Skipping stop for quickLaunch (not supported in UE 5.0)");
        await Task.Delay(TimeSpan.FromSeconds(2));
        
        // Clean up all standalone processes at the end
        ctx.Logger.Info(null, "Terminating all standalone child processes of editor PID {0}", editorPid);
        TerminateChildProcesses(ctx, editorPid);
        await Task.Delay(TimeSpan.FromSeconds(2));
        
        await Task.CompletedTask;
    }
    
    private void TerminateChildProcesses(TestContext ctx, int parentPid)
    {
        try
        {
            // Use WMI to find child processes on Windows
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-Command \"Get-CimInstance Win32_Process | Where-Object {{ $_.ParentProcessId -eq {parentPid} }} | Select-Object -ExpandProperty ProcessId\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            
            using var process = System.Diagnostics.Process.Start(startInfo);
            if (process == null)
            {
                ctx.Logger.Warn(null, "Failed to start PowerShell to enumerate child processes");
                return;
            }
            
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            
            var childPids = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(line => int.TryParse(line.Trim(), out _))
                .Select(line => int.Parse(line.Trim()))
                .ToList();
            
            ctx.Logger.Info(null, "Found {0} child process(es) of editor PID {1}", childPids.Count, parentPid);
            
            foreach (var childPid in childPids)
            {
                try
                {
                    var childProcess = System.Diagnostics.Process.GetProcessById(childPid);
                    ctx.Logger.Info(null, "Terminating child process PID {0} ({1})", childPid, childProcess.ProcessName);
                    childProcess.Kill();
                    childProcess.WaitForExit(5000);
                }
                catch (Exception ex)
                {
                    ctx.Logger.Warn(null, "Failed to terminate child process PID {0}: {1}", childPid, ex.Message);
                }
            }
        }
        catch (Exception ex)
        {
            ctx.Logger.Error(null, "Error during child process termination: {0}", ex.Message);
        }
    }
}
