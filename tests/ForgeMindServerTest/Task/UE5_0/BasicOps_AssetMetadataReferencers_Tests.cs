// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 162 - Asset Metadata Referencers (UE 5.0)
//
// Covers asset metadata and referencer queries through the assumed bridge
// commands: create an asset, set/read/remove metadata, find referencers, and
// sync the content browser to the asset.
// Mis-touch comparison: the created blueprint's IR is snapshotted after the
// metadata round-trip.
// =========================================================================

public sealed class BasicOps_AssetMetadataReferencers : ITestCase
{
    public string Name => "Asset Metadata Referencers (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 162;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        const string assetPath = "/Game/Tests/UE5_0/BasicOps_Asset_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = assetPath,
            parentClass = "Actor",
        }), "created", "create_blueprint BasicOps_Asset_A");

        StepOk(ctx, EditorCall(ctx, "set_asset_metadata", new
        {
            path = assetPath,
            key = "BasicOps",
            value = "Test",
        }), "set", "set_asset_metadata BasicOps_Asset_A");

        StepOk(ctx, EditorCall(ctx, "get_asset_metadata", new
        {
            path = assetPath,
            key = "BasicOps",
        }), "found", "get_asset_metadata BasicOps_Asset_A");

        StepOk(ctx, EditorCall(ctx, "remove_asset_metadata", new
        {
            path = assetPath,
            key = "BasicOps",
        }), "removed", "remove_asset_metadata BasicOps_Asset_A");

        StepOk(ctx, EditorCall(ctx, "find_asset_referencers", new { path = assetPath }),
            "found", "find_asset_referencers BasicOps_Asset_A");

        StepOk(ctx, EditorCall(ctx, "sync_browser_to_assets", new { paths = new[] { assetPath } }),
            "synced", "sync_browser_to_assets BasicOps_Asset_A");

        BlueprintTestHelper.VerifyIrSnapshot(ctx, assetPath);

        // Release the asset so a later case can create the same path.
        StepOk(ctx, EditorCall(ctx, "delete_asset", new { path = assetPath }),
            "deleted", "delete_asset BasicOps_Asset_A after metadata checks");

        await Task.CompletedTask;
    }
}
