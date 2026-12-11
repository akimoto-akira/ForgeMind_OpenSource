// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 184 - Image Authoring DrawRect (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: draw_rect
//
// draw_rect vs fill_rect must stay distinct ops; step order participates.
// Mis-touch comparison is present on both questions (user instruction): each
// one seeds / diffs its baseline under TestRuns/<version>/<asset>.json and
// also asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_DrawRect : ITestCase
{
    public string Name => "Image Authoring DrawRect (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 184;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Basic(ctx);
        BuildQ2_AfterFill(ctx);

        await Task.CompletedTask;
    }

    // Q1: a rectangle border.
    private static void BuildQ1_Basic(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/DrawRect_Basic_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas DrawRect_Basic_A");
        AddImageStep(ctx, a, "draw_rect", "Frame", new
        {
            rect = new double[] { 64, 64, 384, 384 },
            color = new double[] { 0, 1, 0, 1 },
            thickness = 6,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("draw_rect"),
            "DrawRect_Basic_A: draw_rect op missing from canonical IR");
        ctx.AssertTrue(!text.Contains("fill_rect"),
            "DrawRect_Basic_A: draw_rect must not be lowered to fill_rect");
        ctx.AssertTrue(text.Contains("\"thickness\": 6") || text.Contains("\"thickness\":6"),
            "DrawRect_Basic_A: Thickness=6 must enter IR");

        const string b = "/Game/Tests/UE5_0/DrawRect_Basic_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset DrawRect_Basic_B");
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: fill then outline - the order participates (fill -> draw).
    private static void BuildQ2_AfterFill(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/DrawRect_AfterFill_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas DrawRect_AfterFill_A");
        AddImageStep(ctx, a, "fill_rect", "Base", new
        {
            rect = new double[] { 0, 0, 512, 512 },
            color = new double[] { 0.1, 0.1, 0.1, 1 },
        });
        AddImageStep(ctx, a, "draw_rect", "Frame", new
        {
            rect = new double[] { 64, 64, 384, 384 },
            color = new double[] { 1, 0, 0, 1 },
            thickness = 4,
        });

        string text = NormalizedImageGraphText(ctx, a);
        int fillPos = text.IndexOf("fill_rect", StringComparison.Ordinal);
        int drawPos = text.IndexOf("draw_rect", StringComparison.Ordinal);
        ctx.AssertTrue(fillPos >= 0 && drawPos >= 0 && fillPos < drawPos,
            "DrawRect_AfterFill_A: step order must be fill_rect -> draw_rect (reversed order must not compare equal)");

        const string b = "/Game/Tests/UE5_0/DrawRect_AfterFill_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset DrawRect_AfterFill_B");
        VerifyIrSnapshot(ctx, a, b);
    }
}
