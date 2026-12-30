// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 168 - Console Exec (UE 5.0)
//
// Covers executing a console command through the bridge exec_console command.
// No IR to snapshot: the case creates no asset and a console exec carries no
// IR, so a VerifyIrSnapshot baseline would be empty or wrong - the visual
// pass is recorded instead.
// =========================================================================

public sealed class BasicOps_ConsoleExec : ITestCase
{
    public string Name => "Console Exec (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 168;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-06 no IR to diff; this case drives a console command only and creates no asset, so the visual pass is recorded here instead of a VerifyIrSnapshot baseline

        StepOk(ctx, EditorCall(ctx, "exec_console", new { command = "stat fps" }),
            "executed", "exec_console stat fps");

        await Task.CompletedTask;
    }
}
