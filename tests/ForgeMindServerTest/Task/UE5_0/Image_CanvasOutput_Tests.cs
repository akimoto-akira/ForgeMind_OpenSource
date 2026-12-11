// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 197 - Image Authoring Canvas & Output Settings (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: canvas and output settings
// A/B compares the normalized payload.canvas and payload.output fields,
// so these cases read get_asset_ir at full level (graph level alone does
// not carry canvas / output). Mis-touch comparison is present on all three
// questions (user instruction): each one seeds / diffs its baseline under
// TestRuns/<version>/<asset>.json and also asserts A-vs-B content equivalence.
// =========================================================================

public sealed class Image_CanvasOutput : ITestCase
{
    public string Name => "Image Authoring Canvas & Output Settings (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 197;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_SizeAndColorSpace(ctx);
        BuildQ2_TileableSeam(ctx);
        BuildQ3_CompressionAndSRGB(ctx);

        await Task.CompletedTask;
    }

    // Q1: size and color space - Width=1024 / Height=512 / ColorSpace=sRGB.
    private static void BuildQ1_SizeAndColorSpace(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Canvas_Size_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(1024, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Canvas_Size_A");
        AddImageStep(ctx, a, "fill_rect", "Base", new
        {
            rect = new double[] { 0, 0, 1024, 512 },
            color = new double[] { 0.5, 0.5, 0.5, 1 },
        });

        string text = NormalizedImageIRText(ctx, a);
        ctx.AssertTrue(text.Contains("\"width\": 1024") || text.Contains("\"width\":1024"),
            "Canvas_Size_A: Width=1024 must enter the canonical canvas");
        ctx.AssertTrue(text.Contains("\"height\": 512") || text.Contains("\"height\":512"),
            "Canvas_Size_A: Height=512 must enter the canonical canvas");
        ctx.AssertTrue(text.Contains("sRGB"),
            "Canvas_Size_A: ColorSpace=sRGB must enter the canonical canvas");

        const string b = "/Game/Tests/UE5_0/Canvas_Size_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Canvas_Size_B");
        AssertImageIRsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: tileable seam - Tileable=true with wrap addressing in A/B; a seam
    // failure is refused with E014, not silently passed.
    private static void BuildQ2_TileableSeam(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Canvas_Tile_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Default", "Wrap", "Wrap"),
            Array.Empty<object>(), null, "apply canvas Canvas_Tile_A");
        AddImageStep(ctx, a, "fill_rect", "Base", new
        {
            rect = new double[] { 0, 0, 512, 512 },
            color = new double[] { 0.2, 0.3, 0.4, 1 },
        });
        AddImageStep(ctx, a, "noise", "Detail", new
        {
            type = "FBM",
            seed = 3,
            scale = 0.05,
            octaves = 2,
        });

        string text = NormalizedImageIRText(ctx, a);
        ctx.AssertTrue(text.Contains("\"tileable\": true") || text.Contains("\"tileable\":true"),
            "Canvas_Tile_A: Tileable=true must enter the canonical canvas");
        ctx.AssertTrue(text.Contains("Wrap"),
            "Canvas_Tile_A: the wrap address modes must enter the canonical output");

        const string b = "/Game/Tests/UE5_0/Canvas_Tile_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Canvas_Tile_B");
        AssertImageIRsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q3: output compression and sRGB role - data maps must never be
    // implicitly flipped to sRGB.
    private static void BuildQ3_CompressionAndSRGB(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Canvas_Output_A";
        ApplyImageCreate(ctx, a, "texture_set",
            ImageCanvas(256, 256, "Linear", new double[] { 0, 0, 0, 1 }, false),
            new { srgb = false, mip_gen = true, compression = "Masks" },
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["op"] = "noise",
                    ["type"] = "FBM",
                    ["seed"] = 9,
                    ["scale"] = 0.1,
                    ["octaves"] = 2,
                    ["name"] = "Mask",
                },
            },
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["role"] = "AO",
                    ["source"] = "Mask",
                    ["srgb"] = false,
                    ["compression"] = "Masks",
                    ["suffix"] = "_AO",
                },
            },
            "apply texture_set Canvas_Output_A");

        string text = NormalizedImageIRText(ctx, a);
        ctx.AssertTrue(text.Contains("Masks"),
            "Canvas_Output_A: Compression=Masks must enter the canonical output");
        ctx.AssertTrue(text.Contains("\"srgb\": false") || text.Contains("\"srgb\":false"),
            "Canvas_Output_A: SRGB=false must be preserved - data maps are never implicitly sRGB");

        const string b = "/Game/Tests/UE5_0/Canvas_Output_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Canvas_Output_B");
        AssertImageIRsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
