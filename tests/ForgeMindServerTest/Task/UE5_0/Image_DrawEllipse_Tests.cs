// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 181 - Image Authoring DrawEllipse (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: draw_ellipse
//
// Segments must enter IR explicitly (no host-library implicit subdivision).
// Mis-touch comparison is present on both questions (user instruction): each
// one seeds / diffs its baseline under TestRuns/<version>/<asset>.json and
// also asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_DrawEllipse : ITestCase
{
    public string Name => "Image Authoring DrawEllipse (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 181;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Fill(ctx);
        BuildQ2_Segments(ctx);

        await Task.CompletedTask;
    }

    // Q1: filled ellipse, Segments=64.
    private static void BuildQ1_Fill(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/DrawEllipse_Fill_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas DrawEllipse_Fill_A");
        AddImageStep(ctx, a, "draw_ellipse", "Blob", new
        {
            center = new double[] { 256, 256 },
            radius = new double[] { 160, 96 },
            segments = 64,
            color = new double[] { 0, 0.4, 1, 1 },
            fill = true,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("\"segments\": 64") || text.Contains("\"segments\":64"),
            "DrawEllipse_Fill_A: Segments=64 must enter IR explicitly");
        ctx.AssertTrue(text.Contains("\"fill\": true") || text.Contains("\"fill\":true"),
            "DrawEllipse_Fill_A: Fill=true must enter IR");
        ctx.AssertTrue(text.Contains("draw_ellipse"),
            "DrawEllipse_Fill_A: draw_ellipse op missing from canonical IR");

        const string b = "/Game/Tests/UE5_0/DrawEllipse_Fill_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset DrawEllipse_Fill_B");
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: Segments=32, Fill=false - a different explicit decomposition.
    private static void BuildQ2_Segments(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/DrawEllipse_Segments_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas DrawEllipse_Segments_A");
        AddImageStep(ctx, a, "draw_ellipse", "Ring", new
        {
            center = new double[] { 256, 256 },
            radius = new double[] { 160, 96 },
            segments = 32,
            color = new double[] { 1, 1, 0, 1 },
            fill = false,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("\"segments\": 32") || text.Contains("\"segments\":32"),
            "DrawEllipse_Segments_A: Segments=32 must stay distinct from 64");
        ctx.AssertTrue(text.Contains("\"fill\": false") || text.Contains("\"fill\":false"),
            "DrawEllipse_Segments_A: Fill=false must enter IR");

        const string b = "/Game/Tests/UE5_0/DrawEllipse_Segments_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset DrawEllipse_Segments_B");
        VerifyIrSnapshot(ctx, a, b);
    }
}
