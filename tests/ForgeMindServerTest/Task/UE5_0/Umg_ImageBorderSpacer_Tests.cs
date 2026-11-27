// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 144 - UMG Image, Border And Spacer (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - image, border and spacer"
//             (Tasks/UE_5.0UMG/UMG-ImageBorderAndSpacer.md)
//
// Verification chain (spec section 6, done before writing):
//   * Engine source (UE 5.0.3): Image.h - Brush (FSlateBrush) 44, ColorAndOpacity
//     (FLinearColor) 52, bFlipForRightToLeftFlowDirection 60; Border.h -
//     HorizontalAlignment 37, VerticalAlignment 41, bShowEffectWhenDisabled 45,
//     ContentColorAndOpacity (FLinearColor) 49, Padding (FMargin) 57,
//     Background (FSlateBrush, DisplayName "Brush") 61, BrushColor (FLinearColor) 69,
//     DesiredSizeScale (FVector2D) 82; Spacer.h - Size (FVector2D) 27.
//   * SlateBrush.h - CornerRadii (FVector4) 182, ImageSize (FVector2D) 219,
//     Margin (FMargin) 223, TintColor (FSlateColor) 233, OutlineSettings 237,
//     ResourceObject (TObjectPtr<UObject>) 437, DrawAs 454, Tiling 458,
//     Mirroring 463, ImageType 467; enum tables: ESlateBrushDrawType { NoDrawType
//     (DisplayName None), Box, Border, Image, RoundedBox } (:16-35), ESlateBrushTileType
//     { NoTile, Horizontal, Vertical, Both } (:42-58), ESlateBrushMirrorType { NoMirror,
//     Horizontal, Vertical, Both } (:65-81), ESlateBrushRoundingType { FixedRadius,
//     HalfHeightRadius } (:111-121).
//
// Doc/engine divergences (the engine form wins):
//   * ImageType is not EditAnywhere (SlateBrush.h:466 is a plain UPROPERTY()), so the
//     designer cannot write it - the doc's brush text "ImageType=FullColor" is dropped
//     (the Details-search ruling).
//   * Mirroring is not reachable from the Details panel in UE 5.0 (user visual check,
//     2026-11-27), so neither channel authors it (the Details-search ruling).
//   * CornerRadii and RoundingType are likewise absent from the Details panel (user
//     visual check, 2026-11-27), so neither channel authors them either.
//   * TintColor is an FSlateColor (SpecifiedColor + ColorUseRule), so both channels
//     nest the color under SpecifiedColor - a bare (R=..) token is not valid ImportText
//     for it and {r,g,b,a} cannot map onto its members (the ruling No. 143 recorded for
//     TextBlock.ColorAndOpacity).
//   * The doc's texture references move to StarterContent assets the user named
//     (2026-11-24 ruling): T_Concrete_Grime_D / T_Perlin_Noise_M. The material brush
//     uses a dedicated UI-domain material created in this question (2026-11-27 ruling),
//     because a Surface-domain material is refused by the brush Details panel. The
//     missing-reference negative keeps a guaranteed-absent path.
//   * Question 5's missing-reference rejection is asserted on the step channel only
//     (ApplyDsl fails on any bridge refusal, so a DSL block cannot assert "rejected").
//   * The doc's step 6 writes FMargin/FVector2D without parentheses; ImportText parses
//     the parenthesized member form, so both steps carry "(Left=..)" / "(X=..)".
//   * Mis-touch comparison (VerifyIrSnapshot) was inserted here on the user's
//     instruction (spec section 9); it covers all five questions on both channels.
// =========================================================================

public sealed class Umg_ImageBorderSpacer : ITestCase
{
    public string Name => "UMG Image, Border And Spacer (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 144;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_ImageTextureBrush(ctx);
        BuildQ2_ImageNineSliceWholeReplacement(ctx);
        BuildQ3_BorderBackgroundBrushColor(ctx);
        BuildQ4_SpacerBetweenLeaves(ctx);
        BuildQ5_BrushReferenceRefusals(ctx);

        await Task.CompletedTask;
    }

    // Q1: a texture-backed brush with the enum trio, plus color and flow flags.
    private static void BuildQ1_ImageTextureBrush(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Image1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Image1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "Image", name = "Crosshair", parent = "Root",
        }), "added", "add_widget_child Image Crosshair");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Crosshair", property = "Brush",
            value = "(ResourceObject=/Game/StarterContent/Textures/T_Concrete_Grime_D," +
                    "ImageSize=(X=32,Y=32),DrawAs=Image,Tiling=NoTile)",
        }), "set", "set_component_property Crosshair Brush texture reference");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Crosshair", property = "ColorAndOpacity",
            value = "(R=1,G=1,B=1,A=0.8)",
        }), "set", "set_component_property Crosshair ColorAndOpacity");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Crosshair", property = "bFlipForRightToLeftFlowDirection",
            value = true,
        }), "set", "set_component_property Crosshair bFlipForRightToLeftFlowDirection=true");

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);

        const string b1 = "/Game/Tests/UE5_0/Umg_Image1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Image1_B");
        VerifyIrSnapshot(ctx, b1);
        VerifyIrSnapshot(ctx, a1, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "Crosshair");
    }

    // Q2: the whole brush struct is replaced on the second write, never merged.
    private static void BuildQ2_ImageNineSliceWholeReplacement(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Image2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Image2_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "Image", name = "Panel9", parent = "Root",
        }), "added", "add_widget_child Image Panel9");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "Panel9", property = "Brush",
            value = "(ResourceObject=/Game/StarterContent/Textures/T_Perlin_Noise_M," +
                    "DrawAs=Border,Margin=(Left=12,Top=12,Right=12,Bottom=12),Tiling=Both," +
                    "ImageSize=(X=128,Y=128))",
        }), "set", "set_component_property Panel9 Brush nine-slice base");
        // the second write to the same struct property replaces it whole - TintColor rides
        // along instead of merging into the first state
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "Panel9", property = "Brush",
            value = "(ResourceObject=/Game/StarterContent/Textures/T_Perlin_Noise_M," +
                    "DrawAs=Border,Margin=(Left=12,Top=12,Right=12,Bottom=12),Tiling=Both," +
                    "ImageSize=(X=128,Y=128),TintColor=(SpecifiedColor=(R=0.9,G=0.9,B=1.0,A=1.0)))",
        }), "set", "set_component_property Panel9 Brush nine-slice full replacement");

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);

        const string b2 = "/Game/Tests/UE5_0/Umg_Image2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Image2_B");
        VerifyIrSnapshot(ctx, b2);
        VerifyIrSnapshot(ctx, a2, b2);
        ExpectSameWidgetIr(ctx, a2, b2, "Panel9");
    }

    // Q3: Border - Background (not Brush), BrushColor, the widget-owned Padding
    // that shares its name with UBorderSlot.Padding, and the single Content child.
    private static void BuildQ3_BorderBackgroundBrushColor(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Border1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Border1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "Border", name = "Root",
        }), "added", "add_widget_child Border Root");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "BrushColor",
            value = "(R=0.1,G=0.1,B=0.1,A=0.9)",
        }), "set", "set_component_property Root BrushColor");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "Background",
            value = "(DrawAs=Box,ImageSize=(X=16,Y=16),Margin=(Left=4,Top=4,Right=4,Bottom=4))",
        }), "set", "set_component_property Root Background");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "Padding",
            value = "(Left=16,Top=12,Right=16,Bottom=12)",
        }), "set", "set_component_property Root Padding (widget field)");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "ContentColorAndOpacity",
            value = "(R=1,G=1,B=1,A=1)",
        }), "set", "set_component_property Root ContentColorAndOpacity");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "DesiredSizeScale",
            value = "(X=1,Y=1)",
        }), "set", "set_component_property Root DesiredSizeScale");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "bShowEffectWhenDisabled", value = false,
        }), "set", "set_component_property Root bShowEffectWhenDisabled=false");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "TextBlock", name = "Inner", parent = "Root",
        }), "added", "add_widget_child TextBlock Inner under Border Root");
        SetWidgetText(ctx, a3, "Inner", "UmgBorder1", "Treasure Chest");

        CompileAndSave(ctx, a3);

        var children = EditorCall(ctx, "list_widget_children", new { path = a3 });
        StepOk(ctx, children, "found", "list_widget_children Umg_Border1_A");
        ctx.AssertTrue(GetStr(children, "rootWidget") == "Root",
            $"list_widget_children Umg_Border1_A: rootWidget should be Root, got '{GetStr(children, "rootWidget")}'");

        VerifyIrSnapshot(ctx, a3);

        const string b3 = "/Game/Tests/UE5_0/Umg_Border1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Border1_B");
        VerifyIrSnapshot(ctx, b3);
        VerifyIrSnapshot(ctx, a3, b3);
        ExpectSameWidgetIr(ctx, a3, b3, "Inner");
    }

    // Q4: Spacer is a real widget between two leaves.
    private static void BuildQ4_SpacerBetweenLeaves(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Spacer1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Spacer1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "TextBlock", name = "Top", parent = "Root",
        }), "added", "add_widget_child TextBlock Top");
        SetWidgetText(ctx, a4, "Top", "UmgSpacer1", "Header");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "Spacer", name = "Gap", parent = "Root",
        }), "added", "add_widget_child Spacer Gap");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4, component = "Gap", property = "Size", value = new { x = 0.0, y = 24.0 },
        }), "set", "set_component_property Gap Size=(0,24)");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "TextBlock", name = "Bottom", parent = "Root",
        }), "added", "add_widget_child TextBlock Bottom");
        SetWidgetText(ctx, a4, "Bottom", "UmgSpacer1", "Footer");

        CompileAndSave(ctx, a4);

        var children = EditorCall(ctx, "list_widget_children", new { path = a4 });
        StepOk(ctx, children, "found", "list_widget_children Umg_Spacer1_A");
        ctx.AssertTrue(TryGetInt(children, "count", out var count) && count == 4,
            $"list_widget_children Umg_Spacer1_A: expected 4 widgets (Root/Top/Gap/Bottom), got {count}");

        VerifyIrSnapshot(ctx, a4);

        const string b4 = "/Game/Tests/UE5_0/Umg_Spacer1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Spacer1_B");
        VerifyIrSnapshot(ctx, b4);
        VerifyIrSnapshot(ctx, a4, b4);
        ExpectSameWidgetIr(ctx, a4, b4, "Gap");
    }

    // Q5: a brush pointing at a missing asset is refused; a material whose domain is UI
    // passes; a DrawAs value the 5.0 enum does not declare is refused.
    private static void BuildQ5_BrushReferenceRefusals(TestContext ctx)
    {
        const string a5 = "/Game/Tests/UE5_0/Umg_Brush2_A";
        const string uiMat = "/Game/Tests/UE5_0/M_UiBrush";

        // A brush material must be in the UI domain (SlateBrushCustomization.cpp:1150).
        // The StarterContent material is a Surface material, so this question owns one.
        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = uiMat, domain = "UI", blendMode = "Opaque",
        }), "created", "create_material M_UiBrush");
        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = uiMat }),
            "compiled", "compile_material M_UiBrush");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = uiMat }),
            "saved", "save_asset M_UiBrush");

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a5, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Brush2_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "Image", name = "MissingTex", parent = "Root",
        }), "added", "add_widget_child Image MissingTex");
        var missing = EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "MissingTex", property = "Brush",
            value = "(ResourceObject=/Game/StarterContent/Textures/T_DoesNotExist,ImageSize=(X=16,Y=16))",
        });
        ctx.AssertTrue(!GetBool(missing, "set"),
            $"a brush referencing an asset that does not exist was accepted for {a5}: " +
            missing.ToJsonString());
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "Image", name = "MatBrush", parent = "Root",
        }), "added", "add_widget_child Image MatBrush");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "MatBrush", property = "Brush",
            value = $"(ResourceObject={uiMat})",
        }), "set", "set_component_property MatBrush Brush material reference");
        var badDrawAs = EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "MatBrush", property = "Brush",
            value = $"(ResourceObject={uiMat},DrawAs=MaterialResource)",
        });
        ctx.AssertTrue(!GetBool(badDrawAs, "set"),
            $"DrawAs=MaterialResource (absent from ESlateBrushDrawType) was accepted for {a5}: " +
            badDrawAs.ToJsonString());

        CompileAndSave(ctx, a5);
        VerifyIrSnapshot(ctx, a5);

        // the B side mirrors the surviving positive shape only - refusals stay on the
        // step channel because ApplyDsl fails on any bridge refusal
        const string b5 = "/Game/Tests/UE5_0/Umg_Brush2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_Brush2_B");
        VerifyIrSnapshot(ctx, b5);
        VerifyIrSnapshot(ctx, a5, b5);
        ExpectSameWidgetIr(ctx, a5, b5, "MatBrush");
    }
}
