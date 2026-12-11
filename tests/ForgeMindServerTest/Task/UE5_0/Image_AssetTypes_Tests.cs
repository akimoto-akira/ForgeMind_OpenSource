// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 195 - Image Authoring texture2d vs texture_set (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: texture2d and texture_set
// A/B compares assetType / canvas / output / pipeline / sources / maps;
// final asset names stay out of the comparison. texture2d carries no maps
// segment; texture_set carries ordered role/source/suffix channels.
// Mis-touch comparison is present on both questions (user instruction): each
// one seeds / diffs its baseline under TestRuns/<version>/<asset>.json and
// also asserts A-vs-B content equivalence.
// =========================================================================

public sealed class Image_AssetTypes : ITestCase
{
    public string Name => "Image Authoring texture2d vs texture_set (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 195;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_SingleTexture(ctx);
        BuildQ2_PbrSet(ctx);

        await Task.CompletedTask;
    }

    // Q1: a single texture2d - no maps segment is produced.
    private static void BuildQ1_SingleTexture(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Single_Texture_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0.1, 0.1, 0.1, 1 }, false),
            ImageOutput(true, true, "Default", "Wrap", "Wrap"),
            Array.Empty<object>(), null, "apply texture2d Single_Texture_A");
        AddImageStep(ctx, a, "fill_rect", "Base", new
        {
            rect = new double[] { 0, 0, 512, 512 },
            color = new double[] { 0.1, 0.2, 0.3, 1 },
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("fill_rect") && text.Contains("\"maps\":[]"),
            "Single_Texture_A: a texture2d must carry its pipeline and produce no maps segment");

        const string b = "/Game/Tests/UE5_0/Single_Texture_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Single_Texture_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: texture_set role mapping - three maps with roles / sources /
    // suffixes in A/B. The maps section must exist at create time, so the
    // A side declares the full pipeline + maps in one canonical apply.
    private static void BuildQ2_PbrSet(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Pbr_Set_A";
        ApplyImageCreate(ctx, a, "texture_set",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["op"] = "noise",
                    ["type"] = "FBM",
                    ["seed"] = 7,
                    ["scale"] = 0.12,
                    ["octaves"] = 3,
                    ["name"] = "Roughness",
                },
                new Dictionary<string, object?>
                {
                    ["op"] = "height_field",
                    ["source"] = "Roughness",
                    ["profile"] = "Dome",
                    ["edge_falloff"] = 0.2,
                    ["name"] = "Height",
                },
                new Dictionary<string, object?>
                {
                    ["op"] = "height_to_normal",
                    ["source"] = "Height",
                    ["strength"] = 0.5,
                    ["name"] = "Normal",
                },
            },
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["role"] = "Roughness",
                    ["source"] = "Roughness",
                    ["srgb"] = false,
                    ["compression"] = "Masks",
                    ["suffix"] = "_R",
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
                    ["role"] = "Height",
                    ["source"] = "Height",
                    ["srgb"] = false,
                    ["compression"] = "Grayscale",
                    ["suffix"] = "_H",
                },
            },
            "apply texture_set Pbr_Set_A");

        string text = NormalizedImageGraphText(ctx, a);
        var roles = MapRolesInOrder(ctx, a);
        ctx.AssertTrue(roles.Length >= 3 && roles[0] == "Roughness" && roles[1] == "Normal" && roles[2] == "Height",
            "Pbr_Set_A: the maps array must keep its order (Roughness before Normal before Height)");
        ctx.AssertTrue(text.Contains("_R") && text.Contains("_N") && text.Contains("_H"),
            "Pbr_Set_A: the three map suffixes must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/Pbr_Set_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Pbr_Set_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
