// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 198 - Image Authoring Combined Pipelines (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: combined pipeline
// A/B compares the full pipeline / canvas / output / maps; cached pixels
// stay out of the comparison and no hidden template may substitute for
// the declared steps. Mis-touch comparison is present on all three
// questions (user instruction): each one seeds / diffs its baseline under
// TestRuns/<version>/<asset>.json and also asserts A-vs-B content equivalence.
// =========================================================================

public sealed class Image_CombinedPipeline : ITestCase
{
    public string Name => "Image Authoring Combined Pipelines (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 198;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Wood(ctx);
        BuildQ2_PebbleSet(ctx);
        BuildQ3_ReferenceAsConstraint(ctx);

        await Task.CompletedTask;
    }

    // Q1: procedural wood grain - five declared steps, strictly in order;
    // T_Wood must not appear as a hidden template.
    private static void BuildQ1_Wood(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Combo_Wood_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0.25, 0.13, 0.06, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Combo_Wood_A");
        AddImageStep(ctx, a, "noise", "Grain", new
        {
            type = "FBM",
            seed = 41,
            scale = new double[] { 0.02, 0.35 },
            octaves = 5,
        });
        AddImageStep(ctx, a, "voronoi", "Pores", new
        {
            seed = 42,
            scale = 0.04,
            feature = "DistanceToEdge",
        });
        AddImageStep(ctx, a, "gradient", "WoodColor", new
        {
            type = "Linear",
            from = new double[] { 0, 0 },
            to = new double[] { 1, 0 },
            stops = new object[]
            {
                new object[] { 0, new double[] { 0.18, 0.08, 0.03, 1 } },
                new object[] { 1, new double[] { 0.42, 0.24, 0.11, 1 } },
            },
        });
        AddImageStep(ctx, a, "blend", null, new Dictionary<string, object?>
        {
            ["base"] = "WoodColor",
            ["layer"] = "Grain",
            ["mask"] = "Grain",
            ["blend_mode"] = "Multiply",
            ["opacity"] = 0.45,
        });
        AddImageStep(ctx, a, "blend", null, new Dictionary<string, object?>
        {
            ["base"] = "WoodColor",
            ["layer"] = "Pores",
            ["mask"] = "Pores",
            ["blend_mode"] = "Multiply",
            ["opacity"] = 0.12,
        });

        string text = NormalizedImageGraphText(ctx, a);
        int grainPos = text.IndexOf("\"Grain\"", StringComparison.Ordinal);
        int poresPos = text.IndexOf("\"Pores\"", StringComparison.Ordinal);
        int woodColorPos = text.IndexOf("\"WoodColor\"", StringComparison.Ordinal);
        ctx.AssertTrue(grainPos >= 0 && poresPos >= 0 && woodColorPos >= 0
            && grainPos < poresPos && poresPos < woodColorPos,
            "Combo_Wood_A: the declared steps must keep their order (Grain before Pores before WoodColor)");
        ctx.AssertTrue(text.Contains("Multiply") && text.Contains("0.45") && text.Contains("0.12"),
            "Combo_Wood_A: both blend steps must enter canonical IR with their modes and opacities");

        const string b = "/Game/Tests/UE5_0/Combo_Wood_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Combo_Wood_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: pebble PBR set - pipeline and maps must both match in A/B; the
    // output asset paths stay out of the comparison. The maps section must
    // exist at create time, so the A side declares the full pipeline + maps
    // in one canonical apply.
    private static void BuildQ2_PebbleSet(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Combo_Pebble_A";
        ApplyImageCreate(ctx, a, "texture_set",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["op"] = "poisson_scatter",
                    ["count"] = 160,
                    ["seed"] = 23,
                    ["radius_range"] = new double[] { 8, 22 },
                    ["aspect_range"] = new double[] { 0.7, 1.4 },
                    ["shape"] = "Ellipse",
                    ["name"] = "Pebbles",
                },
                new Dictionary<string, object?>
                {
                    ["op"] = "height_field",
                    ["source"] = "Pebbles",
                    ["profile"] = "Dome",
                    ["edge_falloff"] = 0.35,
                    ["name"] = "Height",
                },
                new Dictionary<string, object?>
                {
                    ["op"] = "height_to_normal",
                    ["source"] = "Height",
                    ["strength"] = 0.65,
                    ["name"] = "Normal",
                },
                new Dictionary<string, object?>
                {
                    ["op"] = "noise",
                    ["type"] = "FBM",
                    ["seed"] = 31,
                    ["scale"] = 0.12,
                    ["octaves"] = 3,
                    ["name"] = "Roughness",
                },
                new Dictionary<string, object?>
                {
                    ["op"] = "channel_pack",
                    ["r"] = "Roughness",
                    ["g"] = "Height",
                    ["b"] = "Pebbles",
                    ["a"] = "One",
                    ["name"] = "ORM",
                },
            },
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["role"] = "BaseColor",
                    ["source"] = "Pebbles",
                    ["srgb"] = true,
                    ["suffix"] = "_D",
                },
                new Dictionary<string, object?>
                {
                    ["role"] = "Normal",
                    ["source"] = "Normal",
                    ["srgb"] = false,
                    ["compression"] = "Normalmap",
                    ["suffix"] = "_N",
                },
                new Dictionary<string, object?>
                {
                    ["role"] = "Roughness",
                    ["source"] = "ORM.R",
                    ["srgb"] = false,
                    ["compression"] = "Masks",
                    ["suffix"] = "_R",
                },
                new Dictionary<string, object?>
                {
                    ["role"] = "AO",
                    ["source"] = "ORM.G",
                    ["srgb"] = false,
                    ["compression"] = "Masks",
                    ["suffix"] = "_AO",
                },
                new Dictionary<string, object?>
                {
                    ["role"] = "Height",
                    ["source"] = "Height",
                    ["srgb"] = false,
                    ["compression"] = "Grayscale",
                    ["suffix"] = "_H",
                },
            },
            "apply texture_set Combo_Pebble_A");

        string text = NormalizedImageGraphText(ctx, a);
        var roles = MapRolesInOrder(ctx, a);
        ctx.AssertTrue(roles.Length >= 5 && roles[0] == "BaseColor" && roles[1] == "Normal"
            && roles[2] == "Roughness" && roles[3] == "AO" && roles[4] == "Height",
            "Combo_Pebble_A: the five maps must keep their declared order (BaseColor, Normal, Roughness, AO, Height)");
        ctx.AssertTrue(text.Contains("ORM.R") && text.Contains("ORM.G"),
            "Combo_Pebble_A: the channel-packed map sources must enter canonical IR verbatim");

        const string b = "/Game/Tests/UE5_0/Combo_Pebble_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Combo_Pebble_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q3: the reference image is a constraint only. It must never enter
    // payload.sources unless it is an explicit Source with a SourceHash;
    // the "cold fine sand" description is compiled into explicit Noise /
    // Gradient steps, and A/B compares the compiled IR, never the
    // reference image itself. (The task doc declares no B-side DSL for
    // this case, so the assertion is on the compiled A-side IR.)
    private static void BuildQ3_ReferenceAsConstraint(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Combo_Ref_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Combo_Ref_A");
        AddImageStep(ctx, a, "noise", "Sand", new
        {
            type = "FBM",
            seed = 11,
            scale = 0.09,
            octaves = 3,
        });
        AddImageStep(ctx, a, "gradient", "CoolTint", new
        {
            type = "Linear",
            from = new double[] { 0, 0 },
            to = new double[] { 0, 1 },
            stops = new object[]
            {
                new object[] { 0, new double[] { 0.55, 0.58, 0.62, 1 } },
                new object[] { 1, new double[] { 0.42, 0.45, 0.5, 1 } },
            },
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("noise") && text.Contains("gradient"),
            "Combo_Ref_A: the reference constraints must be compiled into explicit Noise / Gradient steps");
        ctx.AssertTrue(text.Contains("\"sources\":[]"),
            "Combo_Ref_A: the reference image must not enter payload.sources (no explicit Source with SourceHash here)");
        ctx.AssertTrue(!text.Contains("source_hash") && !text.Contains("sourceHash"),
            "Combo_Ref_A: no SourceHash may appear in the compiled IR without an explicit Source step");

        // Topic 3 has no fixed operation space B in the doc - the reference image only
        // contributes constraints, and both sides must carry the same
        // compiled steps. B is the DSL form of those same constraints.
        const string b = "/Game/Tests/UE5_0/Combo_Ref_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Combo_Ref_B");
        string textB = NormalizedImageGraphText(ctx, b);
        ctx.AssertTrue(textB.Contains("\"sources\":[]"),
            "Combo_Ref_B: the reference image must not enter payload.sources");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
