// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 188 - Image Authoring HeightField (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: height_field
// A/B compares Source / Profile / EdgeFalloff / Name and step order.
// HeightField must come after the generating source layer.
// Mis-touch comparison is present on both questions (user instruction):
// each one seeds / diffs its baseline under TestRuns/<version>/<asset>.json
// and also asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_HeightField : ITestCase
{
    public string Name => "Image Authoring HeightField (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 188;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Dome(ctx);
        BuildQ2_Flat(ctx);

        await Task.CompletedTask;
    }

    // Q1: dome height field over a poisson scatter source layer.
    private static void BuildQ1_Dome(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Height_Dome_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Grayscale"),
            Array.Empty<object>(), null, "apply canvas Height_Dome_A");
        AddImageStep(ctx, a, "poisson_scatter", "Cells", new
        {
            count = 120,
            seed = 23,
            radius_range = new double[] { 8, 20 },
            aspect_range = new double[] { 0.8, 1.2 },
            shape = "Ellipse",
        });
        AddImageStep(ctx, a, "height_field", "Height", new
        {
            source = "Cells",
            profile = "Dome",
            edge_falloff = 0.35,
        });

        string text = NormalizedImageGraphText(ctx, a);
        int cellsPos = text.IndexOf("\"Cells\"", StringComparison.Ordinal);
        int heightPos = text.IndexOf("\"Height\"", StringComparison.Ordinal);
        ctx.AssertTrue(cellsPos >= 0 && heightPos >= 0 && cellsPos < heightPos,
            "Height_Dome_A: HeightField must come after its generating source layer (Cells before Height)");
        ctx.AssertTrue(text.Contains("Dome") && text.Contains("0.35"),
            "Height_Dome_A: Profile=Dome and EdgeFalloff=0.35 must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/Height_Dome_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Height_Dome_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: flat profile - a different Profile must not compare equal.
    private static void BuildQ2_Flat(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Height_Flat_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Grayscale"),
            Array.Empty<object>(), null, "apply canvas Height_Flat_A");
        AddImageStep(ctx, a, "noise", "Mask", new
        {
            type = "FBM",
            seed = 8,
            scale = 0.1,
            octaves = 2,
        });
        AddImageStep(ctx, a, "height_field", "Height", new
        {
            source = "Mask",
            profile = "Flat",
            edge_falloff = 0.1,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("Flat") && text.Contains("0.1"),
            "Height_Flat_A: Profile=Flat with EdgeFalloff=0.1 must enter canonical IR");
        ctx.AssertTrue(!text.Contains("Dome"),
            "Height_Flat_A: Profile=Flat must not be normalized into Profile=Dome (different profiles are not equivalent)");

        const string b = "/Game/Tests/UE5_0/Height_Flat_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Height_Flat_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
