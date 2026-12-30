// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 160 - Asset Duplicate Delete Rename (UE 5.0)
//
// Covers asset lifecycle operations: create a blueprint asset, duplicate it,
// rename the duplicate, and delete the renamed asset through bridge commands.
// [VISUAL-PASS] 2026-12-04 no IR to diff; asset is deleted at the end, lifecycle flags checked per step
// =========================================================================

public sealed class BasicOps_AssetDuplicateDeleteRename : ITestCase
{
    public string Name => "Asset Duplicate Delete Rename (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 160;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        const string sourcePath = "/Game/Tests/UE5_0/BasicOps_Asset_A";
        const string duplicatePath = "/Game/Tests/UE5_0/BasicOps_Asset_B";
        const string renamedPath = "/Game/Tests/UE5_0/BasicOps_Asset_C";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = sourcePath,
            parentClass = "Actor",
        }), "created", "create_blueprint BasicOps_Asset_A");

        StepOk(ctx, EditorCall(ctx, "asset_duplicate", new
        {
            source = sourcePath,
            destination = duplicatePath,
        }), "duplicated", "asset_duplicate BasicOps_Asset_A to BasicOps_Asset_B");

        StepOk(ctx, EditorCall(ctx, "asset_rename", new
        {
            source = duplicatePath,
            destination = renamedPath,
        }), "renamed", "asset_rename BasicOps_Asset_B to BasicOps_Asset_C");

        StepOk(ctx, EditorCall(ctx, "delete_asset", new { path = renamedPath }),
            "deleted", "delete_asset BasicOps_Asset_C");

        // Release the source asset so the next case can create the same path.
        StepOk(ctx, EditorCall(ctx, "delete_asset", new { path = sourcePath }),
            "deleted", "delete_asset BasicOps_Asset_A after duplicate/rename");

        await Task.CompletedTask;
    }
}
