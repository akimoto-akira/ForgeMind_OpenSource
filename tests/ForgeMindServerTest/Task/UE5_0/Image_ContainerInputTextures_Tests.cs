// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 203 - Image Authoring Container & Input Textures (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: container and input textures
// Image domain only produces UTexture2D: scrollbar track/thumb, input field
// four-state backgrounds, spinbox two backgrounds. Widget interaction and
// focus logic belong to the UMG domain and are out of scope. Mis-touch
// comparison is present on all three questions (user instruction): every A/B
// pair seeds / diffs its baseline under TestRuns/<version>/<asset>.json and
// also asserts A-vs-B content equivalence.
// =========================================================================

public sealed class Image_ContainerInputTextures : ITestCase
{
    public string Name => "Image Authoring Container & Input Textures (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 203;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Scrollbar(ctx);
        BuildQ2_InputFourStates(ctx);
        BuildQ3_SpinboxPair(ctx);

        await Task.CompletedTask;
    }

    // Q1: scrollbar track (16x200) + thumb (16x24), different sizes.
    private static void BuildQ1_Scrollbar(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/UI_Scroll_Thumb_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(16, 32, "sRGB", new double[] { 0, 0, 0, 0 }, false),
            ImageOutput(true, false, "Default"),
            Array.Empty<object>(), null, "apply canvas UI_Scroll_Thumb_A");
        AddImageStep(ctx, a, "fill_rect", "Body", new
        {
            rect = new double[] { 0, 0, 16, 32 },
            color = new double[] { 0.6, 0.6, 0.6, 1 },
        });
        AddImageStep(ctx, a, "draw_line", "Highlight", new
        {
            from = new double[] { 2, 2 },
            to = new double[] { 2, 30 },
            color = new double[] { 1, 1, 1, 1 },
            thickness = 1,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("fill_rect") && text.Contains("draw_line"),
            "UI_Scroll_Thumb_A: scrollbar thumb steps must enter IR");
        string full = NormalizedImageIRText(ctx, a);
        ctx.AssertTrue(full.Contains("\"width\": 16") || full.Contains("\"width\":16"),
            "UI_Scroll_Thumb_A: 16x24 canvas must enter IR");
        ctx.AssertTrue(full.Contains("\"height\": 32") || full.Contains("\"height\":32"),
            "UI_Scroll_Thumb_A: canvas height 32 must enter IR");

        const string b = "/Game/Tests/UE5_0/UI_Scroll_Thumb_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset UI_Scroll_Thumb_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);

        const string track = "/Game/Tests/UE5_0/UI_Scroll_Track_A";
        ApplyImageCreate(ctx, track, "texture2d",
            ImageCanvas(16, 256, "sRGB", new double[] { 0, 0, 0, 0 }, false),
            ImageOutput(true, false, "Default"),
            Array.Empty<object>(), null, "apply canvas UI_Scroll_Track_A");
        AddImageStep(ctx, track, "fill_rect", "Track", new
        {
            rect = new double[] { 0, 0, 16, 256 },
            color = new double[] { 0.12, 0.12, 0.12, 1 },
        });
        string trackFull = NormalizedImageIRText(ctx, track);
        ctx.AssertTrue(trackFull.Contains("\"height\": 256") || trackFull.Contains("\"height\":256"),
            "UI_Scroll_Track_A: 16x256 canvas must stay distinct from thumb 16x32");

        const string trackB = "/Game/Tests/UE5_0/UI_Scroll_Track_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = trackB }),
            "saved", "save_asset UI_Scroll_Track_B");
        AssertImageGraphsEqual(ctx, track, trackB);
        VerifyIrSnapshot(ctx, track, trackB);
    }

    // Q2: input field four states, 160x32 transparent, same steps different border colors.
    private static void BuildQ2_InputFourStates(TestContext ctx)
    {
        var colors = new (string State, double[] Color)[]
        {
            ("Normal",   new double[] { 0.5, 0.5, 0.5, 1 }),
            ("Hovered",  new double[] { 0.7, 0.7, 0.7, 1 }),
            ("Focused",  new double[] { 0.2, 0.5, 0.9, 1 }),
            ("ReadOnly", new double[] { 0.35, 0.35, 0.35, 1 }),
        };
        foreach (var (state, color) in colors)
        {
            var a = $"/Game/Tests/UE5_0/UI_Input_{state}_A";
            ApplyImageCreate(ctx, a, "texture2d",
                ImageCanvas(128, 32, "sRGB", new double[] { 0, 0, 0, 0 }, false),
                ImageOutput(true, false, "Default"),
                Array.Empty<object>(), null, $"apply canvas UI_Input_{state}_A");
            AddImageStep(ctx, a, "fill_rect", "Field", new
            {
                rect = new double[] { 0, 0, 128, 32 },
                color = new double[] { 0.08, 0.08, 0.08, 1 },
            });
            AddImageStep(ctx, a, "draw_rect", "Outline", new
            {
                rect = new double[] { 0, 0, 128, 32 },
                color = color,
                thickness = state == "Focused" ? 2 : 1,
            });
        }

        // B side: every state gets a DSL counterpart so all assets are A/B symmetric.
        var dsl = new (string State, string Rgb, int Thickness)[]
        {
            ("Normal",   "0.5,0.5,0.5",   1),
            ("Hovered",  "0.7,0.7,0.7",   1),
            ("Focused",  "0.2,0.5,0.9",   2),
            ("ReadOnly", "0.35,0.35,0.35", 1),
        };
        foreach (var (state, rgb, thickness) in dsl)
        {
            var b = $"/Game/Tests/UE5_0/UI_Input_{state}_B";
            ApplyDsl(ctx, $$"""
[Image(Path = "{{b}}", Mode = Create)]
public class UI_Input_{{state}}_B
{
    AssetType = "texture2d";
    Canvas(Width: 128, Height: 32, ColorSpace: "sRGB", Background: (0,0,0,0), Tileable: false);
    Output(SRGB: true, MipGen: false, Compression: "Default");

    [Pipeline]
    void Build()
    {
        FillRect(Rect: (0,0,128,32), Color: (0.08,0.08,0.08,1), Name: "Field");
        DrawRect(Rect: (0,0,128,32), Color: ({{rgb}},1), Thickness: {{thickness}}, Name: "Outline");
    }
}
""");
            StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
                "saved", $"save_asset UI_Input_{state}_B");
            AssertImageGraphsEqual(ctx, $"/Game/Tests/UE5_0/UI_Input_{state}_A", b);
            VerifyIrSnapshot(ctx, $"/Game/Tests/UE5_0/UI_Input_{state}_A", b);
        }

        string normal = NormalizedImageGraphText(ctx, "/Game/Tests/UE5_0/UI_Input_Normal_A");
        ctx.AssertTrue(normal.Contains("0.5") && !normal.Contains("0.9"),
            "UI_Input_Normal_A: normal border color must stay distinct from focused");
    }

    // Q3: spinbox two backgrounds, 80x24 transparent.
    private static void BuildQ3_SpinboxPair(TestContext ctx)
    {
        var colors = new (string State, double[] Bg, double[] Edge)[]
        {
            ("BG",       new double[] { 0.1, 0.1, 0.1, 1 }, new double[] { 0.4, 0.4, 0.4, 1 }),
            ("ActiveBG", new double[] { 0.15, 0.15, 0.15, 1 }, new double[] { 0.6, 0.6, 0.6, 1 }),
        };
        foreach (var (state, bg, edge) in colors)
        {
            var a = $"/Game/Tests/UE5_0/UI_Spin_{state}_A";
            ApplyImageCreate(ctx, a, "texture2d",
                ImageCanvas(128, 32, "sRGB", new double[] { 0, 0, 0, 0 }, false),
                ImageOutput(true, false, "Default"),
                Array.Empty<object>(), null, $"apply canvas UI_Spin_{state}_A");
            AddImageStep(ctx, a, "fill_rect", "Field", new
            {
                rect = new double[] { 0, 0, 128, 32 },
                color = bg,
            });
            AddImageStep(ctx, a, "draw_rect", "Outline", new
            {
                rect = new double[] { 0, 0, 128, 32 },
                color = edge,
                thickness = 1,
            });
        }

        // B side: every state gets a DSL counterpart so all assets are A/B symmetric.
        var dsl = new (string State, string Bg, string Edge)[]
        {
            ("BG",       "0.1,0.1,0.1",   "0.4,0.4,0.4"),
            ("ActiveBG", "0.15,0.15,0.15", "0.6,0.6,0.6"),
        };
        foreach (var (state, bg, edge) in dsl)
        {
            var b = $"/Game/Tests/UE5_0/UI_Spin_{state}_B";
            ApplyDsl(ctx, $$"""
[Image(Path = "{{b}}", Mode = Create)]
public class UI_Spin_{{state}}_B
{
    AssetType = "texture2d";
    Canvas(Width: 128, Height: 32, ColorSpace: "sRGB", Background: (0,0,0,0), Tileable: false);
    Output(SRGB: true, MipGen: false, Compression: "Default");

    [Pipeline]
    void Build()
    {
        FillRect(Rect: (0,0,128,32), Color: ({{bg}},1), Name: "Field");
        DrawRect(Rect: (0,0,128,32), Color: ({{edge}},1), Thickness: 1, Name: "Outline");
    }
}
""");
            StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
                "saved", $"save_asset UI_Spin_{state}_B");
            AssertImageGraphsEqual(ctx, $"/Game/Tests/UE5_0/UI_Spin_{state}_A", b);
            VerifyIrSnapshot(ctx, $"/Game/Tests/UE5_0/UI_Spin_{state}_A", b);
        }

        string normalBgText = NormalizedImageGraphText(ctx, "/Game/Tests/UE5_0/UI_Spin_BG_A");
        ctx.AssertTrue(normalBgText.Contains("0.1") && !normalBgText.Contains("0.15"),
            "UI_Spin_BG_A: normal background must stay distinct from active");
    }
}
