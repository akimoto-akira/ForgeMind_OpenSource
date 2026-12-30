// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 164 - Actor Spawn Destroy Duplicate (UE 5.0)
//
// Covers actor lifecycle operations: spawn an actor, read its details,
// duplicate it, delete it, and list the remaining level actors.
// No IR to snapshot: the case creates no asset and the level's IR (level
// blueprint graph) does not include spawned actors, so a VerifyIrSnapshot
// baseline would be empty or wrong - the visual pass is recorded instead.
// =========================================================================

public sealed class BasicOps_ActorSpawnDestroyDuplicate : ITestCase
{
    public string Name => "Actor Spawn Destroy Duplicate (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 164;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-05 no IR to diff; this case drives actor spawn/duplicate/delete in the current level and creates no asset, so the visual pass is recorded here instead of a VerifyIrSnapshot baseline
        const string actorName = "BasicOps_Actor_A";

        StepOk(ctx, EditorCall(ctx, "spawn_actor", new
        {
            type = "Actor",
            name = actorName,
            location = new[] { 0.0, 0.0, 0.0 },
            rotation = new[] { 0.0, 0.0, 0.0 },
        }), "spawned", "spawn_actor BasicOps_Actor_A");

        StepOk(ctx, EditorCall(ctx, "get_actor_details", new { name = actorName }),
            "found", "get_actor_details BasicOps_Actor_A");

        var duplicate = EditorCall(ctx, "duplicate_actor", new { name = actorName });
        StepOk(ctx, duplicate, "duplicated", "duplicate_actor BasicOps_Actor_A");

        StepOk(ctx, EditorCall(ctx, "delete_actor", new { name = actorName }),
            "deleted", "delete_actor BasicOps_Actor_A");

        // Remove the duplicate too, so no actor lingers in the level for
        // subsequent cases. A missing newName is an interface gap: fail on it
        // rather than silently skipping the cleanup.
        var duplicateName = GetStr(duplicate, "newName");
        ctx.AssertTrue(!string.IsNullOrEmpty(duplicateName),
            "duplicate_actor must echo the new actor name (newName) for cleanup");
        StepOk(ctx, EditorCall(ctx, "delete_actor", new { name = duplicateName }),
            "deleted", $"delete_actor {duplicateName}");

        StepOk(ctx, EditorCall(ctx, "list_level_actors", new { }),
            "found", "list_level_actors");

        await Task.CompletedTask;
    }
}
