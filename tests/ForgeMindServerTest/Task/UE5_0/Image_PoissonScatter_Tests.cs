// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 192 - Image Authoring PoissonScatter (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: poisson_scatter
// A/B compares Count / Seed / RadiusRange / AspectRange / Shape / Name.
// A missing Seed is refused with E013 (covered by the canonicalIR case).
// Mis-touch comparison is present on both questions (user instruction):
// each one seeds / diffs its baseline under TestRuns/<version>/<asset>.json
// and also asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_PoissonScatter : ITestCase
{
    public string Name => "Image Authoring PoissonScatter (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 192;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Ellipse(ctx);
        BuildQ2_Circle(ctx);

        await Task.CompletedTask;
    }

    // Q1: ellipse scatter - Count / Seed / ranges / Shape in A/B.
    private static void BuildQ1_Ellipse(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Poisson_Ellipse_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            Array.Empty<object>(), null, "apply canvas Poisson_Ellipse_A");
        AddImageStep(ctx, a, "poisson_scatter", "Pebbles", new
        {
            count = 160,
            seed = 23,
            radius_range = new double[] { 8, 22 },
            aspect_range = new double[] { 0.7, 1.4 },
            shape = "Ellipse",
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("poisson_scatter") && text.Contains("Ellipse"),
            "Poisson_Ellipse_A: poisson_scatter op with Shape=Ellipse missing from canonical IR");
        ctx.AssertTrue(text.Contains("160") && text.Contains("23") && text.Contains("22") && text.Contains("1.4"),
            "Poisson_Ellipse_A: Count=160 / Seed=23 / ranges must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/Poisson_Ellipse_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Poisson_Ellipse_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: circle scatter - a different Shape must not compare equal; the
    // cached pixels are consistency evidence only.
    private static void BuildQ2_Circle(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Poisson_Circle_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            Array.Empty<object>(), null, "apply canvas Poisson_Circle_A");
        AddImageStep(ctx, a, "poisson_scatter", "Dots", new
        {
            count = 80,
            seed = 24,
            radius_range = new double[] { 12, 18 },
            aspect_range = new double[] { 1, 1 },
            shape = "Circle",
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("Circle") && text.Contains("80") && text.Contains("24"),
            "Poisson_Circle_A: Shape=Circle with Count=80 / Seed=24 must enter canonical IR");
        ctx.AssertTrue(!text.Contains("Ellipse"),
            "Poisson_Circle_A: Shape=Circle must not be normalized into Shape=Ellipse (different shapes are not equivalent)");

        const string b = "/Game/Tests/UE5_0/Poisson_Circle_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Poisson_Circle_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
