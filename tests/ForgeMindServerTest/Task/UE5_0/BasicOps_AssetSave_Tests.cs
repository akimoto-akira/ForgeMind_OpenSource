// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 159 - Asset Save (UE 5.0)
//
// Covers saving an asset: create a blueprint asset, save it through the
// bridge command, and read its info back to confirm the asset exists.
// Mis-touch comparison: the saved blueprint's IR is snapshotted after read-back.
// =========================================================================

public sealed class BasicOps_AssetSave : ITestCase
{
    public string Name => "Asset Save (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 159;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        const string assetPath = "/Game/Tests/UE5_0/BasicOps_Asset_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = assetPath,
            parentClass = "Actor",
        }), "created", "create_blueprint BasicOps_Asset_A");

        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = assetPath }),
            "saved", "save_asset BasicOps_Asset_A");

        StepOk(ctx, EditorCall(ctx, "get_asset_info", new { path = assetPath }),
            "found", "get_asset_info BasicOps_Asset_A");

        BlueprintTestHelper.VerifyIrSnapshot(ctx, assetPath);

        // Release the saved asset so the next case can create the same path.
        StepOk(ctx, EditorCall(ctx, "delete_asset", new { path = assetPath }),
            "deleted", "delete_asset BasicOps_Asset_A after save");

        await Task.CompletedTask;
    }
}
