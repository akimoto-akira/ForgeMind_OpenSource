// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 155 - PIE New Process and Launcher (UE 5.0)
// Covers the toolbar Play menu modes "Standalone Game" and "Quick Launch".
// Both run in a separate process and are expressed through set_pie start only.
// UE 5.0 cannot close standalone processes through the PIE API, so this case
// verifies start acceptance only; the bridge reports an explicit failure when
// a close is requested for those modes. No close/teardown segment is present
// (it cannot be supported and previously broke the companion session).
// [VISUAL-PASS] 2026-12-03 no IR to diff; PIE process launch modes checked visually in editor
// =========================================================================

public sealed class BasicOps_PIE_NewProcessLauncher : ITestCase
{
    public string Name => "PIE New Process and Launcher (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 155;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        var standaloneStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "standaloneGame",
        });
        StepOk(ctx, standaloneStart, "requested", "set_pie start standaloneGame");
        ctx.AssertTrue(GetStr(standaloneStart, "mode") == "standaloneGame",
            "set_pie start -> mode echo must be standaloneGame");

        var launcherStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "quickLaunch",
        });
        StepOk(ctx, launcherStart, "requested", "set_pie start quickLaunch");
        ctx.AssertTrue(GetStr(launcherStart, "mode") == "quickLaunch",
            "set_pie start -> mode echo must be quickLaunch");

        await Task.CompletedTask;
    }
}
