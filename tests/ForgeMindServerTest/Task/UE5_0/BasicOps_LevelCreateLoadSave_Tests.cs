// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 163 - Level Create Load Save (UE 5.0)
//
// Covers level operations: read the current level, create a test level (which
// may report created or loaded), load it, save the current level, and save
// all dirty levels through the assumed bridge commands.
// Mis-touch comparison: the created level's IR (its embedded level blueprint)
// is snapshotted after the save round-trip.
// =========================================================================

public sealed class BasicOps_LevelCreateLoadSave : ITestCase
{
    public string Name => "Level Create Load Save (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 163;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        const string levelPath = "/Game/Tests/UE5_0/BasicOps_Level_A";

        StepOk(ctx, EditorCall(ctx, "get_current_level", new { }),
            "found", "get_current_level");

        var createResponse = EditorCall(ctx, "create_level", new { path = levelPath });
        bool created = GetBool(createResponse, "created");
        bool loaded = GetBool(createResponse, "loaded");
        ctx.AssertTrue(created || loaded,
            "create_level BasicOps_Level_A: neither created nor loaded was reported");

        StepOk(ctx, EditorCall(ctx, "load_level", new { path = levelPath }),
            "loaded", "load_level BasicOps_Level_A");

        StepOk(ctx, EditorCall(ctx, "save_current_level", new { }),
            "saved", "save_current_level");

        StepOk(ctx, EditorCall(ctx, "save_all_dirty_levels", new { }),
            "saved", "save_all_dirty_levels");

        BlueprintTestHelper.VerifyIrSnapshot(ctx, levelPath);

        await Task.CompletedTask;
    }
}
