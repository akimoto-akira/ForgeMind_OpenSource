// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 165 - Actor Selection Transform (UE 5.0)
//
// Covers actor selection and transform operations: spawn an actor, read and
// set the level actor selection, clear it, and set both actor and component
// transforms through the assumed bridge commands.
// No IR to snapshot: the case creates no asset and the level's IR (level
// blueprint graph) does not include spawned actors or their transforms, so a
// VerifyIrSnapshot baseline would be empty or wrong - the visual pass is
// recorded instead.
// =========================================================================

public sealed class BasicOps_ActorSelectionTransform : ITestCase
{
    public string Name => "Actor Selection Transform (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 165;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-05 no IR to diff; this case drives actor selection and transforms in the current level and creates no asset, so the visual pass is recorded here instead of a VerifyIrSnapshot baseline
        // Use a distinct name: the previous case deletes BasicOps_Actor_A and
        // UE keeps the old name reserved while the actor is pending kill, so
        // re-spawning that exact name would collide in the level package.
        const string actorName = "BasicOps_Sel_A";

        StepOk(ctx, EditorCall(ctx, "spawn_actor", new
        {
            type = "Actor",
            name = actorName,
            location = new[] { 0.0, 0.0, 0.0 },
            rotation = new[] { 0.0, 0.0, 0.0 },
        }), "spawned", "spawn_actor BasicOps_Sel_A");

        StepOk(ctx, EditorCall(ctx, "get_selected_level_actors", new { }),
            "found", "get_selected_level_actors");

        StepOk(ctx, EditorCall(ctx, "set_selected_level_actors", new { names = new[] { actorName } }),
            "set", "set_selected_level_actors BasicOps_Sel_A");

        StepOk(ctx, EditorCall(ctx, "clear_actor_selection", new { }),
            "cleared", "clear_actor_selection");

        StepOk(ctx, EditorCall(ctx, "set_actor_transform", new
        {
            name = actorName,
            location = new[] { 1.0, 2.0, 3.0 },
            rotation = new[] { 0.0, 0.0, 90.0 },
            scale = new[] { 1.0, 1.0, 1.0 },
        }), "set", "set_actor_transform BasicOps_Sel_A");

        StepOk(ctx, EditorCall(ctx, "set_component_transform", new
        {
            name = actorName,
            component = "RootComponent",
            location = new[] { 0.0, 0.0, 0.0 },
        }), "set", "set_component_transform BasicOps_Sel_A");

        await Task.CompletedTask;
    }
}
