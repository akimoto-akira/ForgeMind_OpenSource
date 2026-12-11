// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 189 - Image Authoring HeightToNormal (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: height_to_normal
// A/B compares Source / Strength / Name and step order; HeightToNormal
// must come after its source layer. Mis-touch comparison is present on
// both questions (user instruction): each one seeds / diffs its baseline
// under TestRuns/<version>/<asset>.json and also asserts A-vs-B content
// equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_HeightToNormal : ITestCase
{
    public string Name => "Image Authoring HeightToNormal (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 189;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Basic(ctx);
        BuildQ2_Strength(ctx);

        await Task.CompletedTask;
    }

    // Q1: texture_set with a single height-to-normal conversion and a
    // Normal map output. The maps section must exist at create time (a
    // texture_set without maps is refused), so the A side declares the
    // full pipeline + maps in one canonical apply.
    private static void BuildQ1_Basic(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HeightNormal_Basic_A";
        ApplyImageCreate(ctx, a, "texture_set",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["op"] = "noise",
                    ["type"] = "FBM",
                    ["seed"] = 12,
                    ["scale"] = 0.1,
                    ["octaves"] = 3,
                    ["name"] = "Height",
                },
                new Dictionary<string, object?>
                {
                    ["op"] = "height_to_normal",
                    ["source"] = "Height",
                    ["strength"] = 0.65,
                    ["name"] = "Normal",
                },
            },
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["role"] = "Normal",
                    ["source"] = "Normal",
                    ["srgb"] = false,
                    ["compression"] = "Normalmap",
                    ["suffix"] = "_N",
                },
            },
            "apply texture_set HeightNormal_Basic_A");

        string text = NormalizedImageGraphText(ctx, a);
        int heightPos = text.IndexOf("\"Height\"", StringComparison.Ordinal);
        int normalPos = text.IndexOf("\"Normal\"", StringComparison.Ordinal);
        ctx.AssertTrue(heightPos >= 0 && normalPos >= 0 && heightPos < normalPos,
            "HeightNormal_Basic_A: HeightToNormal must come after its source layer (Height before Normal)");
        ctx.AssertTrue(text.Contains("0.65") && text.Contains("_N"),
            "HeightNormal_Basic_A: Strength=0.65 and the Normal map suffix must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/HeightNormal_Basic_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset HeightNormal_Basic_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: strength sensitivity - 1.2 must not compare equal to 0.65.
    private static void BuildQ2_Strength(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HeightNormal_Strength_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Normalmap"),
            Array.Empty<object>(), null, "apply canvas HeightNormal_Strength_A");
        AddImageStep(ctx, a, "noise", "Height", new
        {
            type = "FBM",
            seed = 12,
            scale = 0.1,
            octaves = 3,
        });
        AddImageStep(ctx, a, "height_to_normal", "Normal", new
        {
            source = "Height",
            strength = 1.2,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("1.2"),
            "HeightNormal_Strength_A: Strength=1.2 must enter canonical IR verbatim");
        ctx.AssertTrue(!text.Contains("0.65"),
            "HeightNormal_Strength_A: Strength=1.2 must not be normalized into 0.65 (different strengths are not equivalent)");

        const string b = "/Game/Tests/UE5_0/HeightNormal_Strength_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset HeightNormal_Strength_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
