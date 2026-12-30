// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 177 - PIE Play Menu Player Spawn Location (UE 5.0)
// Covers the "Spawn player at..." section of the toolbar Play menu:
//
//   Current Camera Location -> startAt="currentCameraLocation"
//   Default Player Start    -> startAt="defaultPlayerStart"
//
// Both are expressed through set_pie with the menu mode "Selected Viewport".
// [VISUAL-PASS] 2026-12-07 no IR to diff; spawn location requests checked via requested/startAt flags
// =========================================================================

public sealed class BasicOps_PIE_PlayMenuPlayerLocation : ITestCase
{
    public string Name => "PIE Play Menu Player Spawn Location (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 177;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // Cleanup precondition; a redundant stop reports requested=false.
        EditorCall(ctx, "set_pie", new { action = "stop" });

        var cameraStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "selectedViewport",
            startAt = "currentCameraLocation",
        });
        StepOk(ctx, cameraStart, "requested", "set_pie start currentCameraLocation");
        ctx.AssertTrue(GetStr(cameraStart, "startAt") == "currentCameraLocation",
            "set_pie start -> startAt must be currentCameraLocation");
        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after camera location");

        var playerStartResult = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "selectedViewport",
            startAt = "defaultPlayerStart",
        });
        StepOk(ctx, playerStartResult, "requested", "set_pie start defaultPlayerStart");
        ctx.AssertTrue(GetStr(playerStartResult, "startAt") == "defaultPlayerStart",
            "set_pie start -> startAt must be defaultPlayerStart");
        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after player start");

        await Task.CompletedTask;
    }
}
