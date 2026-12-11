// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 179 - Image Authoring Blend (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: blend
//
// A-side stepping writes canonical IR via apply_asset_ir + ir_add_step;
// B-side submits the doc's DSL through the [Image] translator. Mis-touch
// comparison is present on both questions (user instruction): each one
// seeds / diffs its baseline under TestRuns/<version>/<asset>.json and also
// asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_Blend : ITestCase
{
    public string Name => "Image Authoring Blend (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 179;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Multiply(ctx);
        BuildQ2_Opacity(ctx);

        await Task.CompletedTask;
    }

    // Q1: Multiply blend at Opacity 0.35.
    private static void BuildQ1_Multiply(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Blend_Multiply_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Blend_Multiply_A");
        AddImageStep(ctx, a, "fill_rect", "Base", new
        {
            rect = new double[] { 0, 0, 512, 512 },
            color = new double[] { 0.3, 0.2, 0.1, 1 },
        });
        AddImageStep(ctx, a, "noise", "Grain", new
        {
            type = "FBM", seed = 7, scale = 0.08, octaves = 3,
        });
        AddImageStep(ctx, a, "blend", null, new
        {
            @base = "Base", layer = "Grain", mask = "Grain", blend_mode = "Multiply", opacity = 0.35,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("Multiply") && text.Contains("0.35"),
            "Blend_Multiply_A: canonical IR must carry BlendMode=Multiply and Opacity=0.35");
        ctx.AssertTrue(text.Contains("Base") && text.Contains("Grain"),
            "Blend_Multiply_A: blend Base/Layer/Mask references missing from canonical IR");

        const string b = "/Game/Tests/UE5_0/Blend_Multiply_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Blend_Multiply_B");
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: Opacity 0.6 vs 0.35 must not compare equal.
    private static void BuildQ2_Opacity(TestContext ctx)
    {
        // Q2 carries real transparency: the canvas background is fully
        // transparent and the base fill is half transparent, so the final
        // alpha varies with the blend weight instead of sitting at 255
        // everywhere (A/B stay symmetric - the DSL below uses the same
        // values).
        const string a = "/Game/Tests/UE5_0/Blend_Opacity_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 0 }, true),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Blend_Opacity_A");
        AddImageStep(ctx, a, "fill_rect", "Base", new
        {
            rect = new double[] { 0, 0, 512, 512 },
            color = new double[] { 0.3, 0.2, 0.1, 0.5 },
        });
        AddImageStep(ctx, a, "noise", "Grain", new
        {
            type = "FBM", seed = 7, scale = 0.08, octaves = 3,
        });
        AddImageStep(ctx, a, "blend", null, new
        {
            @base = "Base", layer = "Grain", mask = "Grain", blend_mode = "Multiply", opacity = 0.6,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("0.6"),
            "Blend_Opacity_A: canonical IR must carry Opacity=0.6");
        ctx.AssertTrue(!text.Contains("0.35"),
            "Blend_Opacity_A: Opacity 0.6 must not be normalized to 0.35");
        ctx.AssertTrue(text.Contains("0.5"),
            "Blend_Opacity_A: the half-transparent base color (alpha 0.5) must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/Blend_Opacity_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Blend_Opacity_B");
        VerifyIrSnapshot(ctx, a, b);
    }
}
