// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 175 - PIE Play Menu Viewport Choice (UE 5.0)
// Covers the toolbar Play menu modes "Selected Viewport" and
// "New Editor Window (PIE)". The bridge accepts menu-level `mode` values and
// maps them to the engine's DestinationSlateViewport choice; the test sends
// only action and mode, with no engine-internal fields.
// [VISUAL-PASS] 2026-12-07 no IR to diff; viewport-mode requests checked via requested/mode/viewportMode flags
// =========================================================================

public sealed class BasicOps_PIE_PlayMenuViewport : ITestCase
{
    public string Name => "PIE Play Menu Viewport Choice (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 175;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // Cleanup precondition; a redundant stop reports requested=false.
        EditorCall(ctx, "set_pie", new { action = "stop" });
        // The previous case ran PIE sessions; give the editor a moment to
        // restore its active level viewport before a selectedViewport request.
        await Task.Delay(TimeSpan.FromSeconds(2));

        // selectedViewport first, while the main editor viewport is active.
        var selectedViewportStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "selectedViewport",
        });
        StepOk(ctx, selectedViewportStart, "requested", "set_pie start selectedViewport");
        ctx.AssertTrue(GetStr(selectedViewportStart, "mode") == "selectedViewport",
            "set_pie start selectedViewport -> mode echo must be selectedViewport");
        ctx.AssertTrue(GetStr(selectedViewportStart, "viewportMode") == "selectedViewport",
            "set_pie start selectedViewport -> viewportMode must be selectedViewport");

        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after selectedViewport");
        await Task.Delay(TimeSpan.FromSeconds(2));

        // newEditorWindow last: it takes the active viewport away, so any
        // viewport-dependent mode must be exercised before it.
        var newWindowStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "newEditorWindow",
        });
        StepOk(ctx, newWindowStart, "requested", "set_pie start newEditorWindow");
        ctx.AssertTrue(GetStr(newWindowStart, "mode") == "newEditorWindow",
            "set_pie start newEditorWindow -> mode echo must be newEditorWindow");
        ctx.AssertTrue(GetStr(newWindowStart, "viewportMode") == "newEditorWindow",
            "set_pie start newEditorWindow -> viewportMode must be newEditorWindow");

        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after newEditorWindow");

        await Task.CompletedTask;
    }
}
