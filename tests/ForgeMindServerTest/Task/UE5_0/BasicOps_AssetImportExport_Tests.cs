// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 161 - Asset Import Export (UE 5.0)
//
// Covers asset import through the bridge asset_import_tasks command: import a
// PNG and a WAV into the test folder. Export is not supported yet.
// [VISUAL-PASS] 2026-12-04 no IR to diff; import formats and per-file imported flags checked
// =========================================================================

public sealed class BasicOps_AssetImportExport : ITestCase
{
    public string Name => "Asset Import Export (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 161;
    public bool RequiresOrderFilter => true;
    private const string PngFile = @"d:\ForgeMind\forge_icon.png";
    private const string WavFile = @"d:\ForgeMind\Tools\ForgeMind.MotionStudio\assets\voices\06_Codex.wav";

    public async Task Run(TestContext ctx)
    {
        const string destination = "/Game/Tests/UE5_0";

        StepOk(ctx, EditorCall(ctx, "asset_import_formats", new { }),
            "listed", "asset_import_formats list editor import factories");

        StepOk(ctx, EditorCall(ctx, "asset_import_tasks", new
        {
            files = new[] { PngFile },
            destinationPath = destination,
        }), "imported", "asset_import_tasks PNG into UE5_0 folder");

        StepOk(ctx, EditorCall(ctx, "asset_import_tasks", new
        {
            files = new[] { WavFile },
            destinationPath = destination,
        }), "imported", "asset_import_tasks WAV into UE5_0 folder");

        await Task.CompletedTask;
    }
}
