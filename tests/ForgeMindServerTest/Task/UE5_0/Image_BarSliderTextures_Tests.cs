// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 202 - Image Authoring Bar & Slider Textures (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: bar and slider textures
// Image domain only produces UTexture2D: progress trough/fill, slider bar
// three-state, slider thumb three-state. Fill rules and widget assembly
// belong to the UMG domain and are out of scope. Mis-touch comparison is
// present on all three questions (user instruction): every A/B pair seeds /
// diffs its baseline under TestRuns/<version>/<asset>.json and also asserts
// A-vs-B content equivalence.
// =========================================================================

public sealed class Image_BarSliderTextures : ITestCase
{
    public string Name => "Image Authoring Bar & Slider Textures (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 202;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_ProgressPair(ctx);
        BuildQ2_SliderBars(ctx);
        BuildQ3_SliderThumbs(ctx);

        await Task.CompletedTask;
    }

    // Q1: progress trough (dark) + fill (bright), both 200x20 transparent.
    private static void BuildQ1_ProgressPair(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/UI_Prog_Fill_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(256, 32, "sRGB", new double[] { 0, 0, 0, 0 }, false),
            ImageOutput(true, false, "Default"),
            Array.Empty<object>(), null, "apply canvas UI_Prog_Fill_A");
        AddImageStep(ctx, a, "fill_rect", "Filler", new
        {
            rect = new double[] { 0, 0, 256, 32 },
            color = new double[] { 0.2, 0.6, 0.9, 1 },
        });
        AddImageStep(ctx, a, "draw_rect", "Edge", new
        {
            rect = new double[] { 0, 0, 256, 32 },
            color = new double[] { 0.2, 0.6, 0.9, 1 },
            thickness = 1,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("fill_rect") && text.Contains("draw_rect"),
            "UI_Prog_Fill_A: fill and edge steps must enter canonical IR");
        string full = NormalizedImageIRText(ctx, a);
        ctx.AssertTrue(full.Contains("\"width\": 256") || full.Contains("\"width\":256"),
            "UI_Prog_Fill_A: 256x32 canvas must enter IR");
        ctx.AssertTrue(full.Contains("\"height\": 32") || full.Contains("\"height\":32"),
            "UI_Prog_Fill_A: canvas height 32 must enter IR");

        const string b = "/Game/Tests/UE5_0/UI_Prog_Fill_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset UI_Prog_Fill_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);

        // Trough is a group member with same structure, different colors.
        const string trough = "/Game/Tests/UE5_0/UI_Prog_Trough_A";
        ApplyImageCreate(ctx, trough, "texture2d",
            ImageCanvas(256, 32, "sRGB", new double[] { 0, 0, 0, 0 }, false),
            ImageOutput(true, false, "Default"),
            Array.Empty<object>(), null, "apply canvas UI_Prog_Trough_A");
        AddImageStep(ctx, trough, "fill_rect", "Trough", new
        {
            rect = new double[] { 0, 0, 256, 32 },
            color = new double[] { 0.1, 0.1, 0.1, 1 },
        });
        string troughText = NormalizedImageGraphText(ctx, trough);
        ctx.AssertTrue(troughText.Contains("0.1"),
            "UI_Prog_Trough_A: trough dark color must enter IR distinct from fill");

        const string troughB = "/Game/Tests/UE5_0/UI_Prog_Trough_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = troughB }),
            "saved", "save_asset UI_Prog_Trough_B");
        AssertImageGraphsEqual(ctx, trough, troughB);
        VerifyIrSnapshot(ctx, trough, troughB);
    }

    // Q2: slider bar three states, 200x8 transparent, same steps different colors.
    private static void BuildQ2_SliderBars(TestContext ctx)
    {
        var colors = new (string State, double[] Color)[]
        {
            ("Normal",   new double[] { 0.2, 0.2, 0.2, 1 }),
            ("Hovered",  new double[] { 0.35, 0.35, 0.35, 1 }),
            ("Disabled", new double[] { 0.15, 0.15, 0.15, 1 }),
        };
        foreach (var (state, color) in colors)
        {
            var a = $"/Game/Tests/UE5_0/UI_Slider_Bar{state}_A";
            ApplyImageCreate(ctx, a, "texture2d",
                ImageCanvas(256, 8, "sRGB", new double[] { 0, 0, 0, 0 }, false),
                ImageOutput(true, false, "Default"),
                Array.Empty<object>(), null, $"apply canvas UI_Slider_Bar{state}_A");
            AddImageStep(ctx, a, "fill_rect", "Track", new
            {
                rect = new double[] { 0, 0, 256, 8 },
                color = color,
            });
            AddImageStep(ctx, a, "draw_rect", "Edge", new
            {
                rect = new double[] { 0, 0, 256, 8 },
                color = new double[] { 0.6, 0.6, 0.6, 1 },
                thickness = 1,
            });
        }

        // B side: every state gets a DSL counterpart so all assets are A/B symmetric.
        var dslColors = new (string State, string Rgb)[]
        {
            ("Normal",   "0.2,0.2,0.2"),
            ("Hovered",  "0.35,0.35,0.35"),
            ("Disabled", "0.15,0.15,0.15"),
        };
        foreach (var (state, rgb) in dslColors)
        {
            var b = $"/Game/Tests/UE5_0/UI_Slider_Bar{state}_B";
            ApplyDsl(ctx, $$"""
[Image(Path = "{{b}}", Mode = Create)]
public class UI_Slider_Bar{{state}}_B
{
    AssetType = "texture2d";
    Canvas(Width: 256, Height: 8, ColorSpace: "sRGB", Background: (0,0,0,0), Tileable: false);
    Output(SRGB: true, MipGen: false, Compression: "Default");

    [Pipeline]
    void Build()
    {
        FillRect(Rect: (0,0,256,8), Color: ({{rgb}},1), Name: "Track");
        DrawRect(Rect: (0,0,256,8), Color: (0.6,0.6,0.6,1), Thickness: 1, Name: "Edge");
    }
}
""");
            StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
                "saved", $"save_asset UI_Slider_Bar{state}_B");
            AssertImageGraphsEqual(ctx, $"/Game/Tests/UE5_0/UI_Slider_Bar{state}_A", b);
            VerifyIrSnapshot(ctx, $"/Game/Tests/UE5_0/UI_Slider_Bar{state}_A", b);
        }

        string hovered = NormalizedImageGraphText(ctx, "/Game/Tests/UE5_0/UI_Slider_BarHovered_A");
        ctx.AssertTrue(hovered.Contains("0.35"),
            "UI_Slider_BarHovered_A: hovered color 0.35 must stay distinct from Normal");
    }

    // Q3: slider thumb three states, 24x24 transparent, ellipse + gloss.
    private static void BuildQ3_SliderThumbs(TestContext ctx)
    {
        var colors = new (string State, double[] Color)[]
        {
            ("Normal",  new double[] { 0.8, 0.8, 0.8, 1 }),
            ("Hovered", new double[] { 0.9, 0.9, 0.9, 1 }),
            ("Dragged", new double[] { 0.7, 0.7, 0.7, 1 }),
        };
        foreach (var (state, color) in colors)
        {
            var a = $"/Game/Tests/UE5_0/UI_Slider_Thumb{state}_A";
            ApplyImageCreate(ctx, a, "texture2d",
                ImageCanvas(32, 32, "sRGB", new double[] { 0, 0, 0, 0 }, false),
                ImageOutput(true, false, "Default"),
                Array.Empty<object>(), null, $"apply canvas UI_Slider_Thumb{state}_A");
            AddImageStep(ctx, a, "draw_ellipse", "Thumb", new
            {
                center = new double[] { 16, 16 },
                radius = new double[] { 12, 12 },
                segments = 16,
                color = color,
                fill = true,
            });
            AddImageStep(ctx, a, "draw_ellipse", "Gloss", new
            {
                center = new double[] { 16, 14 },
                radius = new double[] { 6, 5 },
                segments = 12,
                color = new double[] { 1, 1, 1, 1 },
                fill = true,
            });
        }

        // B side: every state gets a DSL counterpart so all assets are A/B symmetric.
        var dslColors = new (string State, string Rgb)[]
        {
            ("Normal",  "0.8,0.8,0.8"),
            ("Hovered", "0.9,0.9,0.9"),
            ("Dragged", "0.7,0.7,0.7"),
        };
        foreach (var (state, rgb) in dslColors)
        {
            var b = $"/Game/Tests/UE5_0/UI_Slider_Thumb{state}_B";
            ApplyDsl(ctx, $$"""
[Image(Path = "{{b}}", Mode = Create)]
public class UI_Slider_Thumb{{state}}_B
{
    AssetType = "texture2d";
    Canvas(Width: 32, Height: 32, ColorSpace: "sRGB", Background: (0,0,0,0), Tileable: false);
    Output(SRGB: true, MipGen: false, Compression: "Default");

    [Pipeline]
    void Build()
    {
        DrawEllipse(Center: (16,16), Radius: (12,12), Segments: 16, Color: ({{rgb}},1), Fill: true, Name: "Thumb");
        DrawEllipse(Center: (16,14), Radius: (6,5), Segments: 12, Color: (1,1,1,1), Fill: true, Name: "Gloss");
    }
}
""");
            StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
                "saved", $"save_asset UI_Slider_Thumb{state}_B");
            AssertImageGraphsEqual(ctx, $"/Game/Tests/UE5_0/UI_Slider_Thumb{state}_A", b);
            VerifyIrSnapshot(ctx, $"/Game/Tests/UE5_0/UI_Slider_Thumb{state}_A", b);
        }

        string dragged = NormalizedImageGraphText(ctx, "/Game/Tests/UE5_0/UI_Slider_ThumbDragged_A");
        ctx.AssertTrue(dragged.Contains("0.7"),
            "UI_Slider_ThumbDragged_A: dragged color 0.7 must stay distinct from Normal");
    }
}
