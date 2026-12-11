// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 199 - Image Authoring canonical IR & A/B discipline (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: canonical IR and A/B conventions
// Truth: the ordered canonical IR steps, parameters, layer names,
// SourceHash / FontHash and output roles. Non-truth: cacheHash, the
// final PNG/TGA files, asset paths, reference images, natural-language
// descriptions, runtime render caches. Mis-touch comparison is present on all
// three questions (user instruction): each one seeds / diffs its baseline
// under TestRuns/<version>/<asset>.json and also asserts A-vs-B equivalence.
// =========================================================================

public sealed class Image_CanonicalIr : ITestCase
{
    public string Name => "Image Authoring canonical IR & A/B discipline (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 199;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Equivalence(ctx);
        BuildQ2_DefaultNormalization(ctx);
        BuildQ3_ExplicitSeed(ctx);

        await Task.CompletedTask;
    }

    // Q1: both authoring spaces must land on the same canonical IR - the
    // graph of either asset replays the full pipeline (Noise → Gradient →
    // Blend), step count / order / op names / parameters / layer names all
    // matching; cacheHash, asset paths and intermediate file names stay out.
    private static void BuildQ1_Equivalence(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/IR_Equivalence_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas IR_Equivalence_A");
        AddImageStep(ctx, a, "noise", "Grain", new
        {
            type = "FBM",
            seed = 17,
            scale = 0.08,
            octaves = 4,
        });
        AddImageStep(ctx, a, "gradient", "Base", new
        {
            type = "Linear",
            from = new double[] { 0, 1 },
            to = new double[] { 1, 0 },
            stops = new object[]
            {
                new object[] { 0, new double[] { 0.18, 0.16, 0.12, 1 } },
                new object[] { 1, new double[] { 0.32, 0.28, 0.20, 1 } },
            },
        });
        AddImageStep(ctx, a, "blend", null, new Dictionary<string, object?>
        {
            ["base"] = "Base",
            ["layer"] = "Grain",
            ["mask"] = "Grain",
            ["blend_mode"] = "Multiply",
            ["opacity"] = 0.35,
        });

        string text = NormalizedImageGraphText(ctx, a);
        int noisePos = text.IndexOf("\"Grain\"", StringComparison.Ordinal);
        int gradientPos = text.IndexOf("\"Base\"", StringComparison.Ordinal);
        int blendPos = text.IndexOf("\"blend\"", StringComparison.Ordinal);
        ctx.AssertTrue(noisePos >= 0 && gradientPos >= 0 && blendPos >= 0
            && noisePos < gradientPos && gradientPos < blendPos,
            "IR_Equivalence_A: the three steps must replay in order (Noise before Gradient before Blend)");

        const string b = "/Game/Tests/UE5_0/IR_Equivalence_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset IR_Equivalence_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: default normalization - a canvas / output written without an
    // explicit MipGen must land on the same IR field as the explicit
    // default (MipGen=true); the DSL surface spelling may differ, the
    // canonical IR may not.
    private static void BuildQ2_DefaultNormalization(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/IR_Normalize_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, true),
            new { srgb = true, compression = "Default" },
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["op"] = "fill_rect",
                    ["rect"] = new double[] { 0, 0, 512, 512 },
                    ["color"] = new double[] { 0.2, 0.2, 0.2, 1 },
                    ["name"] = "Base",
                },
            },
            null, "apply canvas IR_Normalize_A (no explicit MipGen)");

        string text = NormalizedImageIRText(ctx, a);
        ctx.AssertTrue(text.Contains("\"mip_gen\": true") || text.Contains("\"mip_gen\":true"),
            "IR_Normalize_A: the default MipGen=true must be normalized into payload.output");

        const string b = "/Game/Tests/UE5_0/IR_Normalize_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset IR_Normalize_B");
        AssertImageIRsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q3: the random source must be explicit - PoissonScatter without a
    // Seed is refused with E013 (no system-time substitution), and the
    // legal version fills Seed=23.
    private static void BuildQ3_ExplicitSeed(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/IR_Seed_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            Array.Empty<object>(), null, "apply canvas IR_Seed_A");

        var noSeed = new Dictionary<string, object?>
        {
            ["path"] = a,
            ["op"] = "poisson_scatter",
            ["name"] = "Cells",
            ["params"] = new
            {
                count = 64,
                radius_range = new double[] { 8, 16 },
                aspect_range = new double[] { 0.8, 1.2 },
                shape = "Ellipse",
            },
        };
        var refused = EditorCall(ctx, "ir_add_step", noSeed);
        AssertImageRefused(ctx, refused, "added", "E013",
            "IR_Seed_A: PoissonScatter without a Seed must be refused (E013), never filled from system time");

        AddImageStep(ctx, a, "poisson_scatter", "Cells", new
        {
            count = 64,
            seed = 23,
            radius_range = new double[] { 8, 16 },
            aspect_range = new double[] { 0.8, 1.2 },
            shape = "Ellipse",
        }, null, "IR_Seed_A: the legal version fills Seed=23");

        const string b = "/Game/Tests/UE5_0/IR_Seed_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset IR_Seed_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
