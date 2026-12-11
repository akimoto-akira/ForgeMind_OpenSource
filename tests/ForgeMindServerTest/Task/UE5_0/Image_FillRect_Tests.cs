// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 186 - Image Authoring FillRect (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: fill_rect
// A/B compares Rect / Color / Name and step order. Mis-touch comparison
// is present on both questions (user instruction): each one seeds / diffs
// its baseline under TestRuns/<version>/<asset>.json and also asserts
// A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_FillRect : ITestCase
{
    public string Name => "Image Authoring FillRect (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 186;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Background(ctx);
        BuildQ2_Local(ctx);

        await Task.CompletedTask;
    }

    // Q1: solid background - one fill_rect; Rect / Color / Name in A/B.
    private static void BuildQ1_Background(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/FillRect_Background_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas FillRect_Background_A");
        AddImageStep(ctx, a, "fill_rect", "Base", new
        {
            rect = new double[] { 0, 0, 512, 512 },
            color = new double[] { 0.15, 0.25, 0.35, 1 },
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("fill_rect"),
            "FillRect_Background_A: fill_rect op missing from canonical IR");
        ctx.AssertTrue(text.Contains("Base") && text.Contains("512") && text.Contains("0.15"),
            "FillRect_Background_A: Rect / Color / Name must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/FillRect_Background_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset FillRect_Background_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: local patch - two fill_rects; order and parameters both in A/B.
    private static void BuildQ2_Local(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/FillRect_Local_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas FillRect_Local_A");
        AddImageStep(ctx, a, "fill_rect", "Base", new
        {
            rect = new double[] { 0, 0, 512, 512 },
            color = new double[] { 0.1, 0.1, 0.1, 1 },
        });
        AddImageStep(ctx, a, "fill_rect", "Patch", new
        {
            rect = new double[] { 128, 128, 256, 256 },
            color = new double[] { 0.9, 0.2, 0.1, 1 },
        });

        string text = NormalizedImageGraphText(ctx, a);
        int basePos = text.IndexOf("\"Base\"", StringComparison.Ordinal);
        int patchPos = text.IndexOf("\"Patch\"", StringComparison.Ordinal);
        ctx.AssertTrue(basePos >= 0 && patchPos >= 0 && basePos < patchPos,
            "FillRect_Local_A: the two fill_rect steps must keep their order (Base before Patch)");
        ctx.AssertTrue(text.Contains("128") && text.Contains("256") && text.Contains("0.9"),
            "FillRect_Local_A: the Patch rect and color must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/FillRect_Local_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset FillRect_Local_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
