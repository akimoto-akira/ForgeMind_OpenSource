// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 171 - Log Message Log (UE 5.0)
//
// Covers message log and output log operations through bridge commands:
// write a log message, open the message log, and focus the output log.
// [VISUAL-PASS] 2026-12-04 no IR to diff; log operations checked via per-step flags
// =========================================================================

public sealed class BasicOps_LogMessageLog : ITestCase
{
    public string Name => "Log Message Log (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 171;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        StepOk(ctx, EditorCall(ctx, "message_log_write", new
        {
            message = "BasicOps log check",
            verbosity = "Log",
        }), "written", "message_log_write");

        StepOk(ctx, EditorCall(ctx, "message_log_open", new { }),
            "opened", "message_log_open");

        StepOk(ctx, EditorCall(ctx, "output_log_focus", new { }),
            "focused", "output_log_focus");

        await Task.CompletedTask;
    }
}
