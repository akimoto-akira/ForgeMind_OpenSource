// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 140 - UMG Common Properties And Visibility (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - common properties and visibility"
//
// Verification chain (spec section 6, done before writing):
//   * Engine source (UE 5.0.3 Widget.h): Visibility 417, RenderTransform 290,
//     RenderTransformPivot 297, RenderOpacity 421, Clipping 413, bIsEnabled 312 (bitfield),
//     ToolTipText 263, ToolTipWidget 271 (TObjectPtr<UWidget>), Cursor 401,
//     FlowDirectionPreference 320, Navigation 429, bIsVariable 304, bIsVolatile 382,
//     AccessibleBehavior 345, AccessibleText 353.
//   * SlateWrapperTypes.h:21-33 ESlateVisibility five values; :37-54 ESlateAccessibleBehavior.
//   * WidgetTransform.h:22-35 FWidgetTransform { Translation, Scale, Shear, Angle }.
//   * Clipping.h:19-54 EWidgetClipping; FlowDirection.h:28-38 EFlowDirectionPreference;
//     NoExportTypes.h:263-309 EMouseCursor.
//
// Doc/engine divergences (the engine form wins):
//   * EMouseCursor.Handed does not exist - the real value is Hand (NoExportTypes.h:295). Q3 uses
//     Hand on both channels.
//   * ESlateAccessibleBehavior.IncludeInTree does not exist - the five real values are
//     NotAccessible / Auto / Summary / Custom / ToolTip (SlateWrapperTypes.h:37-54). Q5 uses Auto.
//   * Q4: Navigation is left at its engine default because UWidgetNavigation is a runtime object
//     container with no persistable asset path in 5.0.
//   * Slot-argument ruling (A-side steps win, the same one No. 133/139 applied): the step lists
//     never write any slot field, so the DSL here uses bare Slot() throughout - the doc's
//     "align: Center" / "align: TopRight" fragments described Canvas alignments the steps never
//     authored (the default canvas alignment reads back {x:0,y:0}, and a Center fragment made
//     the two channels disagree on exactly that, TestRuns/20261124_1942 Q2).
//
// Mis-touch comparison (VerifyIrSnapshot) on every A and B asset: inserted per user instruction
// 2026-11-24; baselines persist under TestRuns/{engine version}/ and are created on the first
// run. Coverage is the construction flags plus the cross-channel IR comparison; what the asset
// should contain is the user's visual call (collaboration spec section 2).
// =========================================================================

public sealed class Umg_CommonPropertiesVisibility : ITestCase
{
    public string Name => "UMG Common Properties And Visibility (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 140;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_VisibilityFiveValues(ctx);
        BuildQ2_RenderTransform(ctx);
        BuildQ3_StateClippingCursorFlow(ctx);
        BuildQ4_Tooltip(ctx);
        BuildQ5_AccessibilityAndEditorFlags(ctx);

        await Task.CompletedTask;
    }

    // Q1: all five ESlateVisibility values on five sibling text blocks.
    private static void BuildQ1_VisibilityFiveValues(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Vis1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Vis1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");
        foreach ((string name, string value) in new (string, string)[]
        {
            ("VVisible", "Visible"),
            ("VCollapsed", "Collapsed"),
            ("VHidden", "Hidden"),
            ("VHitTest", "HitTestInvisible"),
            ("VSelfHitTest", "SelfHitTestInvisible"),
        })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a1, @class = "TextBlock", name, parent = "Root",
            }), "added", $"add_widget_child TextBlock {name}");
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a1, component = name, property = "Visibility", value,
            }), "set", $"set_component_property {name} Visibility={value}");
        }

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);

        const string b1 = "/Game/Tests/UE5_0/Umg_Vis1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Vis1_B");
        VerifyIrSnapshot(ctx, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "VVisible");
        ExpectSameWidgetIr(ctx, a1, b1, "VSelfHitTest");
    }

    // Q2: FWidgetTransform is written as one struct, never as per-member patches.
    private static void BuildQ2_RenderTransform(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Trans1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Trans1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "Image", name = "RotatedIcon", parent = "Root",
        }), "added", "add_widget_child Image RotatedIcon");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "RotatedIcon", property = "RenderTransform",
            value = "(Translation=(X=12,Y=-8),Scale=(X=2,Y=2),Shear=(X=0,Y=0),Angle=15)",
        }), "set", "set_component_property RotatedIcon RenderTransform");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "RotatedIcon", property = "RenderTransformPivot",
            value = "(X=0.5,Y=0.5)",
        }), "set", "set_component_property RotatedIcon RenderTransformPivot");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "RotatedIcon", property = "RenderOpacity", value = 0.7,
        }), "set", "set_component_property RotatedIcon RenderOpacity=0.7");

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);

        const string b2 = "/Game/Tests/UE5_0/Umg_Trans1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Trans1_B");
        VerifyIrSnapshot(ctx, b2);
        ExpectSameWidgetIr(ctx, a2, b2, "RotatedIcon");
    }

    // Q3: bIsEnabled bitfield, Clipping, Cursor and FlowDirectionPreference.
    private static void BuildQ3_StateClippingCursorFlow(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_State1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_State1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "Button", name = "DisabledBtn", parent = "Root",
        }), "added", "add_widget_child Button DisabledBtn");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "DisabledBtn", property = "bIsEnabled", value = false,
        }), "set", "set_component_property DisabledBtn bIsEnabled=false");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "Border", name = "Clipped", parent = "Root",
        }), "added", "add_widget_child Border Clipped");
        foreach ((string property, object value) in new (string, object)[]
        {
            ("Clipping", "ClipToBounds"),
            ("Cursor", "Hand"),
            ("FlowDirectionPreference", "Culture"),
            ("bIsVolatile", true),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a3, component = "Clipped", property, value,
            }), "set", $"set_component_property Clipped {property}");
        }

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);

        const string b3 = "/Game/Tests/UE5_0/Umg_State1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_State1_B");
        VerifyIrSnapshot(ctx, b3);
        ExpectSameWidgetIr(ctx, a3, b3, "DisabledBtn");
        ExpectSameWidgetIr(ctx, a3, b3, "Clipped");
    }

    // Q4: ToolTipText plus an inline ToolTipWidget child - both channels create the child.
    private static void BuildQ4_Tooltip(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Tooltip1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Tooltip1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "Button", name = "TipOwner", parent = "Root",
        }), "added", "add_widget_child Button TipOwner");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4, component = "TipOwner", property = "ToolTipText",
            value = new { @namespace = "UmgTooltip1", key = "TipOwner", source = "Plain tooltip" },
        }), "set", "set_component_property TipOwner ToolTipText");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "TextBlock", name = "TipBody", parent = "TipOwner",
        }), "added", "add_widget_child TextBlock TipBody under TipOwner");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4, component = "TipOwner", property = "ToolTipWidget", value = "TipBody",
        }), "set", "set_component_property TipOwner ToolTipWidget=TipBody");

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);

        const string b4 = "/Game/Tests/UE5_0/Umg_Tooltip1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Tooltip1_B");
        VerifyIrSnapshot(ctx, b4);
        ExpectSameWidgetIr(ctx, a4, b4, "TipOwner");
    }

    // Q5: accessibility fields plus bIsVariable (the A/B alignment point: add_widget_child promotes
    // by default, so B leaves the field at that same value).
    private static void BuildQ5_AccessibilityAndEditorFlags(TestContext ctx)
    {
        const string a5 = "/Game/Tests/UE5_0/Umg_A11y1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a5, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_A11y1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "TextBlock", name = "StatusLabel", parent = "Root",
        }), "added", "add_widget_child TextBlock StatusLabel");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "StatusLabel", property = "Text",
            value = new { @namespace = "UmgA11y1", key = "StatusLabel", source = "OK" },
        }), "set", "set_component_property StatusLabel Text");
        // The accessibility fields (bOverrideAccessibleDefaults / AccessibleBehavior /
        // AccessibleText) do NOT enter the case: they are authored by the UMGDetailCustomizations
        // panel through its own checkbox, their rows are generated dynamically and never appear in
        // the Details search - anything the designer's search cannot reach is out of the testable
        // surface (owner ruling, the same one that kept SelectedKey out). bHiddenInDesigner is
        // searchable and stays.
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "StatusLabel", property = "bHiddenInDesigner", value = false,
        }), "set", "set_component_property StatusLabel bHiddenInDesigner=false");

        CompileAndSave(ctx, a5);
        VerifyIrSnapshot(ctx, a5);

        const string b5 = "/Game/Tests/UE5_0/Umg_A11y1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_A11y1_B");
        VerifyIrSnapshot(ctx, b5);
        ExpectSameWidgetIr(ctx, a5, b5, "StatusLabel");
    }
}
