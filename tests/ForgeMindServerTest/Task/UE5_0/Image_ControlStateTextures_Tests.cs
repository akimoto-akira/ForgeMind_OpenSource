// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 201 - Image Authoring Control State Textures (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: control state textures
// Image domain only produces UTexture2D: transparent-background icon,
// button four-state texture set, checkbox nine-state texture set. Widget
// brush/style assembly belongs to the UMG domain and is out of scope.
// Mis-touch comparison is present on all three questions (user instruction):
// every asset seeds / diffs its baseline under TestRuns/<version>/<asset>.json,
// and A/B-equivalent pairs also assert content equivalence.
// =========================================================================

public sealed class Image_ControlStateTextures : ITestCase
{
    public string Name => "Image Authoring Control State Textures (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 201;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_TransparentIcon(ctx);
        BuildQ2_ButtonFourStates(ctx);
        BuildQ3_CheckboxNineStates(ctx);

        await Task.CompletedTask;
    }

    // Q1: transparent-background icon with ellipse + rect on alpha-zero canvas.
    private static void BuildQ1_TransparentIcon(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/UI_Icon_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(64, 64, "sRGB", new double[] { 0, 0, 0, 0 }, false),
            ImageOutput(true, false, "Default"),
            Array.Empty<object>(), null, "apply canvas UI_Icon_A");
        AddImageStep(ctx, a, "draw_ellipse", "IconBase", new
        {
            center = new double[] { 32, 32 },
            radius = new double[] { 28, 28 },
            segments = 32,
            color = new double[] { 0.9, 0.7, 0.2, 1 },
            fill = true,
        });
        AddImageStep(ctx, a, "draw_rect", "Mark", new
        {
            rect = new double[] { 24, 24, 16, 16 },
            color = new double[] { 1, 1, 1, 1 },
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("draw_ellipse") && text.Contains("draw_rect"),
            "UI_Icon_A: icon steps must enter canonical IR");
        string full = NormalizedImageIRText(ctx, a);
        ctx.AssertTrue(full.Contains("\"width\": 64") || full.Contains("\"width\":64"),
            "UI_Icon_A: 64x64 canvas must enter IR");
        ctx.AssertTrue(full.Contains("\"background\": [0,0,0,0]") || full.Contains("\"background\":[0,0,0,0]"),
            "UI_Icon_A: transparent background must enter IR");

        const string b = "/Game/Tests/UE5_0/UI_Icon_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset UI_Icon_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: four button-state textures on transparent canvas, same steps, different colors.
    private static void BuildQ2_ButtonFourStates(TestContext ctx)
    {
        var colors = new (string State, double[] Color)[]
        {
            ("Normal",   new double[] { 0.2, 0.3, 0.5, 1 }),
            ("Hovered",  new double[] { 0.3, 0.5, 0.8, 1 }),
            ("Pressed",  new double[] { 0.1, 0.2, 0.4, 1 }),
            ("Disabled", new double[] { 0.4, 0.4, 0.4, 1 }),
        };
        foreach (var (state, color) in colors)
        {
            var a = $"/Game/Tests/UE5_0/UI_Btn_{state}_A";
            ApplyImageCreate(ctx, a, "texture2d",
                ImageCanvas(128, 64, "sRGB", new double[] { 0, 0, 0, 0 }, false),
                ImageOutput(true, false, "Default"),
                Array.Empty<object>(), null, $"apply canvas UI_Btn_{state}_A");
            AddImageStep(ctx, a, "fill_rect", "Face", new
            {
                rect = new double[] { 0, 0, 128, 64 },
                color = color,
            });
            AddImageStep(ctx, a, "draw_rect", "Edge", new
            {
                rect = new double[] { 0, 0, 128, 64 },
                color = new double[] { 1, 1, 1, 1 },
                thickness = 2,
            });
            VerifyIrSnapshot(ctx, a);
        }

        // B side: one representative state (Normal) proves the DSL form; the
        // other three states are A-side only group members per task doc.
        const string bNorm = "/Game/Tests/UE5_0/UI_Btn_Normal_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = bNorm }),
            "saved", "save_asset UI_Btn_Normal_B");
        AssertImageGraphsEqual(ctx, "/Game/Tests/UE5_0/UI_Btn_Normal_A", bNorm);
        VerifyIrSnapshot(ctx, bNorm, "/Game/Tests/UE5_0/UI_Btn_Normal_A");

        string text = NormalizedImageGraphText(ctx, "/Game/Tests/UE5_0/UI_Btn_Pressed_A");
        ctx.AssertTrue(text.Contains("0.1") && text.Contains("0.2") && text.Contains("0.4"),
            "UI_Btn_Pressed_A: pressed-state color must enter IR distinct from Normal");
    }

    // Q3: nine checkbox-state textures, same 32x32 transparent canvas.
    private static void BuildQ3_CheckboxNineStates(TestContext ctx)
    {
        var states = new[]
        {
            "Unchecked", "UncheckedHovered", "UncheckedPressed",
            "Checked", "CheckedHovered", "CheckedPressed",
            "Undetermined", "UndeterminedHovered", "UndeterminedPressed",
        };
        foreach (var state in states)
        {
            var a = $"/Game/Tests/UE5_0/UI_Chk_{state}_A";
            ApplyImageCreate(ctx, a, "texture2d",
                ImageCanvas(32, 32, "sRGB", new double[] { 0, 0, 0, 0 }, false),
                ImageOutput(true, false, "Default"),
                Array.Empty<object>(), null, $"apply canvas UI_Chk_{state}_A");
            AddImageStep(ctx, a, "draw_rect", "Box", new
            {
                rect = new double[] { 2, 2, 28, 28 },
                color = new double[] { 1, 1, 1, 1 },
                thickness = 2,
            });
            if (!state.StartsWith("Unchecked", StringComparison.Ordinal))
            {
                var to = state.StartsWith("Undetermined", StringComparison.Ordinal)
                    ? new double[] { 24, 16 }
                    : new double[] { 14, 24 };
                AddImageStep(ctx, a, "draw_line", "Mark", new
                {
                    from = new double[] { 8, 16 },
                    to = to,
                    color = new double[] { 1, 1, 1, 1 },
                    thickness = 3,
                });
            }
            VerifyIrSnapshot(ctx, a);
        }

        // B side: one Checked representative proves the DSL form.
        const string b = "/Game/Tests/UE5_0/UI_Chk_Checked_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset UI_Chk_Checked_B");
        AssertImageGraphsEqual(ctx, "/Game/Tests/UE5_0/UI_Chk_Checked_A", b);
        VerifyIrSnapshot(ctx, b, "/Game/Tests/UE5_0/UI_Chk_Checked_A");

        string uncheckedText = NormalizedImageGraphText(ctx, "/Game/Tests/UE5_0/UI_Chk_Unchecked_A");
        ctx.AssertTrue(!uncheckedText.Contains("draw_line"),
            "UI_Chk_Unchecked_A: unchecked state must have no mark line");
    }
}
