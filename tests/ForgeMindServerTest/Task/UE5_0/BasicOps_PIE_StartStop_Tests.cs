// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 149 - PIE Start and Stop (UE 5.0)
// The toolbar Play menu mode "Selected Viewport" is expressed as
// mode="selectedViewport". set_pie only requests a session; the real state
// change happens over the next frames.
//
// Accidental-touch comparison (spec section 9): this case starts and stops a PIE
// session and reads the current level - it creates no asset, so there is no IR
// structure to snapshot. A VerifyIrSnapshot baseline would be empty or wrong,
// which is worse than no comparison, so the visual-pass marker inside Run is
// used instead.
// =========================================================================

public sealed class BasicOps_PIE_StartStop : ITestCase
{
    public string Name => "PIE Start and Stop (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 149;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-01 no IR to diff; this case starts and stops a PIE session only and creates no asset, so the visual pass is recorded here instead of a VerifyIrSnapshot baseline

        // Cleanup precondition: a redundant stop is acknowledged with requested=false,
        // so no business flag is asserted on this initial normalization call.
        EditorCall(ctx, "set_pie", new { action = "stop" });

        var startResult = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "selectedViewport",
        });
        StepOk(ctx, startResult, "requested", "set_pie start selectedViewport");
        ctx.AssertTrue(GetStr(startResult, "mode") == "selectedViewport",
            "set_pie start -> mode echo must be selectedViewport");

        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "get_current_level", new { }), "found", "get_current_level after start");

        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop");

        await Task.CompletedTask;
    }
}
