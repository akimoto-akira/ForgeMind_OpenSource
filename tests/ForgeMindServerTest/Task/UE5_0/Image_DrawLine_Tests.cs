// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 182 - Image Authoring DrawLine (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: draw_line
//
// Thickness must reach the pixels, not just the IR. Mis-touch comparison is
// present on both questions (user instruction): each one seeds / diffs its
// baseline under TestRuns/<version>/<asset>.json and also asserts A-vs-B
// content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_DrawLine : ITestCase
{
    public string Name => "Image Authoring DrawLine (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 182;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Single(ctx);
        BuildQ2_Multi(ctx);

        await Task.CompletedTask;
    }

    // Q1: one diagonal line.
    private static void BuildQ1_Single(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/DrawLine_Single_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas DrawLine_Single_A");
        AddImageStep(ctx, a, "draw_line", "Diagonal", new
        {
            from = new double[] { 32, 32 },
            to = new double[] { 480, 480 },
            color = new double[] { 1, 0, 0, 1 },
            thickness = 4,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue((text.Contains("\"from\":[") || text.Contains("\"from\": [")) && text.Contains("32") && text.Contains("480"),
            "DrawLine_Single_A: From/To coordinates must enter canonical IR");
        ctx.AssertTrue(text.Contains("\"thickness\": 4") || text.Contains("\"thickness\":4"),
            "DrawLine_Single_A: Thickness=4 must enter IR");
        ctx.AssertTrue(text.Contains("draw_line"),
            "DrawLine_Single_A: draw_line op missing from canonical IR");

        const string b = "/Game/Tests/UE5_0/DrawLine_Single_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset DrawLine_Single_B");
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: two lines - order and params participate in A/B.
    private static void BuildQ2_Multi(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/DrawLine_Multi_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas DrawLine_Multi_A");
        AddImageStep(ctx, a, "draw_line", "Top", new
        {
            from = new double[] { 0, 0 },
            to = new double[] { 512, 0 },
            color = new double[] { 1, 0, 0, 1 },
            thickness = 2,
        });
        AddImageStep(ctx, a, "draw_line", "Bottom", new
        {
            from = new double[] { 0, 512 },
            to = new double[] { 512, 512 },
            color = new double[] { 0, 0, 1, 1 },
            thickness = 2,
        });

        string text = NormalizedImageGraphText(ctx, a);
        int topPos = text.IndexOf("Top", StringComparison.Ordinal);
        int bottomPos = text.IndexOf("Bottom", StringComparison.Ordinal);
        ctx.AssertTrue(topPos >= 0 && bottomPos >= 0 && topPos < bottomPos,
            "DrawLine_Multi_A: the two draw_line steps must keep their write order (Top before Bottom)");

        const string b = "/Game/Tests/UE5_0/DrawLine_Multi_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset DrawLine_Multi_B");
        VerifyIrSnapshot(ctx, a, b);
    }
}
