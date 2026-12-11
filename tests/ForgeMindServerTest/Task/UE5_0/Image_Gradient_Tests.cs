// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 187 - Image Authoring Gradient (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: gradient
// A/B compares Type / From / To / Stops / Name. Mis-touch comparison
// is present on both questions (user instruction): each one seeds / diffs
// its baseline under TestRuns/<version>/<asset>.json and also asserts
// A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_Gradient : ITestCase
{
    public string Name => "Image Authoring Gradient (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 187;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Linear(ctx);
        BuildQ2_Radial(ctx);

        await Task.CompletedTask;
    }

    // Q1: linear gradient - Stops array order participates in A/B.
    private static void BuildQ1_Linear(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Gradient_Linear_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Gradient_Linear_A");
        AddImageStep(ctx, a, "gradient", "Sand", new
        {
            type = "Linear",
            from = new double[] { 0, 1 },
            to = new double[] { 1, 0 },
            stops = new object[]
            {
                new object[] { 0, new double[] { 0.1, 0.1, 0.1, 1 } },
                new object[] { 1, new double[] { 0.8, 0.7, 0.5, 1 } },
            },
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("gradient") && text.Contains("Linear"),
            "Gradient_Linear_A: gradient op with Type=Linear missing from canonical IR");
        int stop0 = text.IndexOf("0.1", StringComparison.Ordinal);
        int stop1 = text.IndexOf("0.8", StringComparison.Ordinal);
        ctx.AssertTrue(stop0 >= 0 && stop1 >= 0 && stop0 < stop1,
            "Gradient_Linear_A: the Stops array must enter canonical IR in order");

        const string b = "/Game/Tests/UE5_0/Gradient_Linear_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Gradient_Linear_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: radial gradient - Type and stops in A/B, cache hash excluded.
    // From/To are pixel coordinates in the executor (default To = (W, 0)):
    // center (256, 256) with radius 256 keeps a visible white-to-black glow.
    private static void BuildQ2_Radial(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Gradient_Radial_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Gradient_Radial_A");
        AddImageStep(ctx, a, "gradient", "Glow", new
        {
            type = "Radial",
            from = new double[] { 256, 256 },
            to = new double[] { 512, 256 },
            stops = new object[]
            {
                new object[] { 0, new double[] { 1, 1, 1, 1 } },
                new object[] { 1, new double[] { 0, 0, 0, 1 } },
            },
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("Radial") && text.Contains("Glow"),
            "Gradient_Radial_A: Type=Radial and Name must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/Gradient_Radial_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Gradient_Radial_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
