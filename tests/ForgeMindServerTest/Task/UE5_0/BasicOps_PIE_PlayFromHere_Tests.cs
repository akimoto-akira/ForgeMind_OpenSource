// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 152 - Play From Here (UE 5.0)
// The toolbar Play menu expresses this as "Selected Viewport" plus
// "Current Camera Location" under "Spawn player at...". The bridge maps
// startAt="currentCameraLocation" to the active viewport camera location and
// rotation; the test sends only action, mode and startAt.
// =========================================================================

public sealed class BasicOps_PIE_PlayFromHere : ITestCase
{
    public string Name => "Play From Here (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 152;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-01 no IR to diff; PIE control operation verified by visual inspection
        
        // Cleanup precondition; a redundant stop reports requested=false.
        EditorCall(ctx, "set_pie", new { action = "stop" });
        await Task.Delay(TimeSpan.FromSeconds(20));

        var cameraStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "selectedViewport",
            startAt = "currentCameraLocation",
        });
        StepOk(ctx, cameraStart, "requested", "set_pie start selectedViewport/currentCameraLocation");
        ctx.AssertTrue(GetStr(cameraStart, "mode") == "selectedViewport",
            "set_pie start -> mode echo must be selectedViewport");
        ctx.AssertTrue(GetStr(cameraStart, "startAt") == "currentCameraLocation",
            "set_pie start -> startAt must be currentCameraLocation");
        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after currentCameraLocation");
        await Task.Delay(TimeSpan.FromSeconds(10));

        await Task.CompletedTask;
    }
}
