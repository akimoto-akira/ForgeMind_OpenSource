// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 185 - Image Authoring DrawTriangle (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: draw_triangle
//
// Mis-touch comparison is present on both questions (user instruction):
// each one seeds / diffs its baseline under TestRuns/<version>/<asset>.json
// and also asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_DrawTriangle : ITestCase
{
    public string Name => "Image Authoring DrawTriangle (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 185;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Single(ctx);
        BuildQ2_Combo(ctx);

        await Task.CompletedTask;
    }

    // Q1: one triangle.
    private static void BuildQ1_Single(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/DrawTriangle_Single_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas DrawTriangle_Single_A");
        AddImageStep(ctx, a, "draw_triangle", "Tri", new
        {
            points = new object[]
            {
                new double[] { 256, 64 },
                new double[] { 64, 448 },
                new double[] { 448, 448 },
            },
            color = new double[] { 0, 0.4, 1, 1 },
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("draw_triangle"),
            "DrawTriangle_Single_A: draw_triangle op missing from canonical IR");
        ctx.AssertTrue(text.Contains("256") && text.Contains("64") && text.Contains("448"),
            "DrawTriangle_Single_A: the three point coordinates must enter canonical IR in order");

        const string b = "/Game/Tests/UE5_0/DrawTriangle_Single_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset DrawTriangle_Single_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: two triangles - order and Name participate in A/B.
    private static void BuildQ2_Combo(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/DrawTriangle_Combo_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas DrawTriangle_Combo_A");
        AddImageStep(ctx, a, "draw_triangle", "TL", new
        {
            points = new object[]
            {
                new double[] { 64, 64 },
                new double[] { 256, 64 },
                new double[] { 64, 256 },
            },
            color = new double[] { 1, 0, 0, 1 },
        });
        AddImageStep(ctx, a, "draw_triangle", "BR", new
        {
            points = new object[]
            {
                new double[] { 448, 448 },
                new double[] { 256, 448 },
                new double[] { 448, 256 },
            },
            color = new double[] { 0, 1, 0, 1 },
        });

        string text = NormalizedImageGraphText(ctx, a);
        int tlPos = text.IndexOf("\"TL\"", StringComparison.Ordinal);
        int brPos = text.IndexOf("\"BR\"", StringComparison.Ordinal);
        ctx.AssertTrue(tlPos >= 0 && brPos >= 0 && tlPos < brPos,
            "DrawTriangle_Combo_A: the two triangles must keep their order (TL before BR) and carry Name in A/B");

        const string b = "/Game/Tests/UE5_0/DrawTriangle_Combo_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset DrawTriangle_Combo_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
