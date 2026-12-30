// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 151 - Simulate In Editor (UE 5.0)
// The toolbar Play menu calls this mode "Simulate". The bridge maps the menu
// mode to a SIE session in the active level viewport; the test sends only
// action and mode, with no engine-internal fields. Switching back to PIE is
// expressed by starting the "Selected Viewport" mode.
//
// Accidental-touch comparison (spec section 9): this case drives PIE/SIE session
// commands only - it creates no asset, so there is no IR structure to snapshot.
// A VerifyIrSnapshot baseline would be empty or wrong, which is worse than no
// comparison, so the visual-pass marker inside Run is used instead.
// =========================================================================

public sealed class BasicOps_PIE_SIE : ITestCase
{
    public string Name => "Simulate In Editor (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 151;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-01 no IR to diff; this case drives PIE/SIE session commands only and creates no asset, so the visual pass is recorded here instead of a VerifyIrSnapshot baseline

        // Cleanup precondition; a redundant stop reports requested=false.
        EditorCall(ctx, "set_pie", new { action = "stop" });
        await Task.Delay(TimeSpan.FromSeconds(10));

        var sieStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "simulate",
        });
        StepOk(ctx, sieStart, "requested", "set_pie start simulate");
        ctx.AssertTrue(GetStr(sieStart, "mode") == "simulate",
            "set_pie start simulate -> mode echo must be simulate");
        ctx.AssertTrue(GetStr(sieStart, "viewportMode") == "selectedViewport",
            "set_pie start simulate -> viewportMode must be selectedViewport; Simulate must run in the active level viewport, not a new window");
        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "get_current_level", new { }), "found", "get_current_level during SIE");
        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop SIE before switching to PIE");
        await Task.Delay(TimeSpan.FromSeconds(10));

        var selectedViewportStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "selectedViewport",
        });
        StepOk(ctx, selectedViewportStart, "requested", "set_pie start selectedViewport after simulate");
        ctx.AssertTrue(GetStr(selectedViewportStart, "mode") == "selectedViewport",
            "set_pie start after simulate -> mode echo must be selectedViewport");
        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after SIE");
        await Task.Delay(TimeSpan.FromSeconds(10));

        await Task.CompletedTask;
    }
}
