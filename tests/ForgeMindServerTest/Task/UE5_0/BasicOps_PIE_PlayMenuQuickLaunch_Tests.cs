// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 176 - PIE Play Menu Quick Launch (UE 5.0)
// Covers the "Quick Launch" section of the toolbar Play menu with the menu-level
// mode "quickLaunch". The bridge maps it to the Launcher destination and uses
// the editor's configured launch target; no device field is exposed.
// [VISUAL-PASS] 2026-12-07 no IR to diff; quickLaunch request checked via requested/mode flags
// =========================================================================

public sealed class BasicOps_PIE_PlayMenuQuickLaunch : ITestCase
{
    public string Name => "PIE Play Menu Quick Launch (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 176;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // Cleanup precondition; a redundant stop reports requested=false.
        EditorCall(ctx, "set_pie", new { action = "stop" });

        var quickLaunchStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "quickLaunch",
        });
        StepOk(ctx, quickLaunchStart, "requested", "set_pie start quickLaunch");
        ctx.AssertTrue(GetStr(quickLaunchStart, "mode") == "quickLaunch",
            "set_pie start -> mode echo must be quickLaunch");

        // UE needs time to launch the standalone game, and the gap makes it observable.
        await Task.Delay(TimeSpan.FromSeconds(100));

        // Quick Launch runs as a standalone process the editor cannot stop, so the
        // bridge reports requested=false. Assert the refusal itself rather than
        // treating it as a failure or swallowing it.
        var quickLaunchStop = EditorCall(ctx, "set_pie", new { action = "stop" });
        ctx.AssertTrue(!GetBool(quickLaunchStop, "requested"),
            "set_pie stop after quickLaunch must report requested=false (standalone process cannot be stopped)");

        await Task.CompletedTask;
    }
}
