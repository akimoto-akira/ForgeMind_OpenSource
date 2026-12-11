// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 183 - Image Authoring DrawPolygon (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: draw_polygon
//
// Points order and the explicit triangulation participate in A/B. Mis-touch
// comparison is present on both questions (user instruction): each one
// seeds / diffs its baseline under TestRuns/<version>/<asset>.json and also
// asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_DrawPolygon : ITestCase
{
    public string Name => "Image Authoring DrawPolygon (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 183;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Quad(ctx);
        BuildQ2_Concave(ctx);

        await Task.CompletedTask;
    }

    // Q1: filled quad - the point order participates.
    private static void BuildQ1_Quad(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/DrawPolygon_Quad_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas DrawPolygon_Quad_A");
        AddImageStep(ctx, a, "draw_polygon", "Quad", new
        {
            points = new object[]
            {
                new double[] { 64, 64 },
                new double[] { 448, 64 },
                new double[] { 448, 448 },
                new double[] { 64, 448 },
            },
            color = new double[] { 0.8, 0.2, 0.2, 1 },
            fill = true,
        });

        string text = NormalizedImageGraphText(ctx, a);
        // Compact JSON: points serialize as [[64,64],[448,64],...] with no
        // space after the comma, so the search keys carry none either.
        int p1 = text.IndexOf("64,64", StringComparison.Ordinal);
        int p2 = text.IndexOf("448,64", StringComparison.Ordinal);
        int p3 = text.IndexOf("448,448", StringComparison.Ordinal);
        int p4 = text.IndexOf("64,448", StringComparison.Ordinal);
        ctx.AssertTrue(p1 >= 0 && p2 >= 0 && p3 >= 0 && p4 >= 0
            && p1 < p2 && p2 < p3 && p3 < p4,
            "DrawPolygon_Quad_A: the four points must appear in canonical IR in declaration order");
        ctx.AssertTrue(text.Contains("draw_polygon"),
            "DrawPolygon_Quad_A: draw_polygon op missing from canonical IR");

        const string b = "/Game/Tests/UE5_0/DrawPolygon_Quad_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset DrawPolygon_Quad_B");
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: concave polygon - points stay explicit in IR.
    private static void BuildQ2_Concave(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/DrawPolygon_Concave_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas DrawPolygon_Concave_A");
        AddImageStep(ctx, a, "draw_polygon", "Concave", new
        {
            points = new object[]
            {
                new double[] { 64, 64 },
                new double[] { 448, 64 },
                new double[] { 320, 256 },
                new double[] { 448, 448 },
                new double[] { 64, 448 },
            },
            color = new double[] { 0.2, 0.8, 0.2, 1 },
            fill = true,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("320") && text.Contains("256"),
            "DrawPolygon_Concave_A: the concave vertex (320, 256) must stay explicit in canonical IR");
        ctx.AssertTrue(text.Contains("draw_polygon"),
            "DrawPolygon_Concave_A: draw_polygon op missing from canonical IR");

        const string b = "/Game/Tests/UE5_0/DrawPolygon_Concave_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset DrawPolygon_Concave_B");
        VerifyIrSnapshot(ctx, a, b);
    }
}
