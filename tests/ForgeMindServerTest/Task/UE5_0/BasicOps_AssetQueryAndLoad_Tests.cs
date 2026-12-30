// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 158 - Asset Query And Load (UE 5.0)
//
// Covers the basic asset query and load surface: create a blueprint asset,
// list assets in the test folder, read asset info, and load the asset.
// Mis-touch comparison: the created blueprint's IR is snapshotted after load.
// =========================================================================

public sealed class BasicOps_AssetQueryAndLoad : ITestCase
{
    public string Name => "Asset Query And Load (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 158;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        const string assetPath = "/Game/Tests/UE5_0/BasicOps_Asset_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = assetPath,
            parentClass = "Actor",
        }), "created", "create_blueprint BasicOps_Asset_A");

        StepOk(ctx, EditorCall(ctx, "list_assets", new
        {
            path = "/Game/Tests/UE5_0",
            recursive = false,
        }), "found", "list_assets UE5_0 folder");

        StepOk(ctx, EditorCall(ctx, "get_asset_info", new { path = assetPath }),
            "found", "get_asset_info BasicOps_Asset_A");

        StepOk(ctx, EditorCall(ctx, "load_asset", new { path = assetPath }),
            "loaded", "load_asset BasicOps_Asset_A");

        BlueprintTestHelper.VerifyIrSnapshot(ctx, assetPath);

        // This case creates the asset but never saves it. Release the in-memory
        // asset so the next case (Asset Save) can create the same path fresh.
        StepOk(ctx, EditorCall(ctx, "delete_asset", new { path = assetPath }),
            "deleted", "delete_asset BasicOps_Asset_A after query");

        await Task.CompletedTask;
    }
}
