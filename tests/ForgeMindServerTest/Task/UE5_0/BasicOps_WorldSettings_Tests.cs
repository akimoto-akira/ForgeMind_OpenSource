// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 166 - World Settings (UE 5.0)
//
// Covers world settings through the assumed bridge commands: create a
// blueprint GameMode asset, read the world settings of the current level,
// then point DefaultGameMode at the created blueprint.
// Mis-touch comparison: the created GameMode blueprint's IR is snapshotted
// after the property round-trip.
// =========================================================================

public sealed class BasicOps_WorldSettings : ITestCase
{
    public string Name => "World Settings (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 166;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        const string gameModePath = "/Game/Tests/UE5_0/BasicOps_GameMode_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = gameModePath,
            parentClass = "GameModeBase",
        }), "created", "create_blueprint BasicOps_GameMode_A");

        StepOk(ctx, EditorCall(ctx, "get_world_settings", new { }),
            "found", "get_world_settings");

        StepOk(ctx, EditorCall(ctx, "set_world_settings_property", new
        {
            property = "DefaultGameMode",
            value = gameModePath,
        }), "set", "set_world_settings_property DefaultGameMode");

        BlueprintTestHelper.VerifyIrSnapshot(ctx, gameModePath);

        await Task.CompletedTask;
    }
}
