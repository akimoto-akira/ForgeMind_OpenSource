// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 130 - UMG Button CheckBox Slider (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - button, checkbox and slider"
//             (Tasks UMG group; the doc file name is the Chinese phrase for that,
//             which cannot be written in source)
//
// UButton + UButtonSlot, UCheckBox, USlider, UTextBlock and UCanvasPanel
// (UE 5.0.3 Runtime/UMG/Public/Components/*.h).
//
// Verification chain (spec section 6, done before writing):
//   * Button.h declares WidgetStyle (FButtonStyle), ColorAndOpacity, BackgroundColor
//     (FSlateColor), ClickMethod (EButtonClickMethod), TouchMethod (EButtonTouchMethod),
//     PressMethod (EButtonPressMethod), IsFocusable and the OnClicked family of dynamic
//     multicast delegates. CheckBox.h declares CheckedState (ECheckBoxState), WidgetStyle
//     (FCheckBoxStyle), HorizontalAlignment, ClickMethod, TouchMethod, PressMethod and
//     IsFocusable. Slider.h declares Value, MinValue, MaxValue, StepSize, Orientation
//     (EOrientation), SliderBarColor, SliderHandleColor, IndentHandle, Locked,
//     MouseUsesStep, RequiresControllerLock, IsFocusable and OnValueChanged.
//     ButtonSlot.h carries Padding (FMargin) plus HorizontalAlignment / VerticalAlignment.
//   * ECheckBoxState (SlateCore Types/SlateEnums.h) has exactly three entries -
//     Unchecked / Checked / Undetermined - and UCheckBox has no bIsChecked property at all;
//     the check state is ECheckBoxState CheckedState. Question 3 pins both facts.
//   * Step-command contract (read from the handlers; the UMG requirement documents carry no
//     step-command reference): widget properties go through
//       set_component_property { path, component, property, value } -> set
//     and slot attributes through the dedicated
//       set_widget_slot_property { path, widget, property, value } -> set
//     whose property field takes the IR vocabulary (ButtonSlotKeys = padding / hAlign / vAlign
//     / align), never a C++ member name.
//   * ForgeMind.SpkTool "translate" on every B-side block below -> 0 diagnostics.
//
// Doc/engine divergences (the engine form wins over the doc wording):
//   * Question 2 drives the button's content slot with set_component_property and engine
//     member names (Padding / HorizontalAlignment / VerticalAlignment on the TextBlock).
//     Those attributes live on the UButtonSlot object, not on the widget, so the case writes
//     them through set_widget_slot_property with the IR keys (padding / hAlign / vAlign).
//   * The requirement documents that the doc cites - IR Rules §2.4 and Domain Support §2.3 - name
//     CheckBox bIsChecked, Slider barColor, Button onClick / style, and a fourth
//     ECheckBoxState value VisuallyCue. None of those four exist in 5.0.3: the real names are
//     CheckedState, SliderBarColor, OnClicked and WidgetStyle, and the enum has three values.
//     Question 3 asserts the rejection of bIsChecked instead of quietly using it, so the
//     requirement error stays visible in the suite.
//   * Question 4's DSL gives the label slot a Padding(0, 0, 20, 0) that the A-side step list never
//     sets, so the two halves of the doc describe different assets. Per the standing rule that the
//     A-side steps win when one task doc disagrees with itself, the DSL here carries no padding on
//     the label; box-slot padding is covered by No. 129 question 2 and loses nothing.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's naming
// of this file (collaboration spec section 9: only once the user points at the file). Three points per
// question: the A-side self baseline after compile and save, the B-side self baseline after save_asset,
// and one A/B parity read taken between them. The shared gate asks level=graph, which the widget handler
// answers with the whole definition (FWidgetIRHandler::Read has no level branches), so what freezes is
// the widgetTree with the authored properties and slot values; CountContentUnits counts a widgetTree as
// content, so a UMG definition is not refused for having no graph nodes. First run seeds each baseline,
// second run diffs it.
// =========================================================================

public sealed class Umg_ButtonCheckBoxSlider : ITestCase
{
    public string Name => "UMG Button CheckBox Slider (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 130;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_ButtonStyleAndContent(ctx);
        BuildQ2_ButtonSlotSingleContent(ctx);
        BuildQ3_CheckBoxThreeState(ctx);
        BuildQ4_SliderRangeAndStep(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: Button - style, click methods and one piece of content
    // =====================================================================

    private static void BuildQ1_ButtonStyleAndContent(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Button1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1,
            parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Button1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "Button", name = "StartButton", parent = "Root",
        }), "added", "add_widget_child Button StartButton under Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "StartText", parent = "StartButton",
        }), "added", "add_widget_child TextBlock StartText inside StartButton");

        SetWidgetText(ctx, a1, "StartText", "UmgButton1", "Start Game");

        foreach (string method in new[] { "ClickMethod", "TouchMethod", "PressMethod" })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a1, component = "StartButton", property = method, value = "DownAndUp",
            }), "set", $"set_component_property StartButton {method}=DownAndUp");
        }

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "StartButton", property = "IsFocusable", value = true,
        }), "set", "set_component_property StartButton IsFocusable=true");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1,
            component = "StartButton",
            property = "BackgroundColor",
            value = "(R=0.2,G=0.4,B=0.9,A=1)",
        }), "set", "set_component_property StartButton BackgroundColor");

        // The task doc's A-step list omits two writes its own B fragment makes (Slot(align: Bottom)
        // and WidgetStyle.Normal.DrawAs = Box), yet its verification note asks for cross-channel
        // equality AND names the nested brush as the point of the question. Closing that gap on the
        // A side keeps the question's intent: an object value goes through JsonValueToUProperty,
        // which merges member-wise, so only DrawAs changes and the rest of the brush keeps its
        // engine defaults - exactly what the DSL channel produces.
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "StartButton", property = "align", value = "Bottom",
        }), "set", "set_widget_slot_property StartButton align=Bottom");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1,
            component = "StartButton",
            property = "WidgetStyle",
            value = new { Normal = new { DrawAs = "Box" } },
        }), "set", "set_component_property StartButton WidgetStyle.Normal.DrawAs=Box");

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);   // A-side self baseline
        // Button holds one content child, and that child is the text block - what the asset shows is
        // the visual call; the cross-channel comparison below proves both channels built the same one

        // -- B-side: DSL --
        const string b1 = "/Game/Tests/UE5_0/Umg_Button1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Button1_B");
        VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a1, b1, "StartButton");
    }

    // =====================================================================
    // Q2: ButtonSlot - the Content form and the Slot().With form must not
    //     produce two contents
    // =====================================================================

    private static void BuildQ2_ButtonSlotSingleContent(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Button2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2,
            parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Button2_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "Button", name = "WideButton",
        }), "added", "add_widget_child Button WideButton");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "TextBlock", name = "BtnLabel", parent = "WideButton",
        }), "added", "add_widget_child TextBlock BtnLabel inside WideButton");
        SetWidgetText(ctx, a2, "BtnLabel", "UmgButton2", "Click me");

        // slot attributes of the content, through the slot vocabulary
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2,
            widget = "BtnLabel",
            property = "padding",
            value = new { left = 20.0, top = 8.0, right = 20.0, bottom = 8.0 },
        }), "set", "set_widget_slot_property BtnLabel padding=(20,8,20,8)");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2, widget = "BtnLabel", property = "hAlign", value = "HAlign_Center",
        }), "set", "set_widget_slot_property BtnLabel hAlign=HAlign_Center");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2, widget = "BtnLabel", property = "vAlign", value = "VAlign_Center",
        }), "set", "set_widget_slot_property BtnLabel vAlign=VAlign_Center");

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);   // A-side self baseline
        // the engine gives a Button one content slot; both channels state that one child here

        // -- B-side: DSL, the Slot(...).With(...) spelling of the same content --
        const string b2 = "/Game/Tests/UE5_0/Umg_Button2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Button2_B");
        VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a2, b2, "WideButton");
    }

    // =====================================================================
    // Q3: CheckBox - the three real states, and the two names that do not exist
    // =====================================================================

    private static void BuildQ3_CheckBoxThreeState(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Check1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3,
            parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Check1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");

        foreach (string box in new[] { "bRunOnFoot", "bTriState" })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a3, @class = "CheckBox", name = box, parent = "Root",
            }), "added", $"add_widget_child CheckBox {box} under Root");
        }

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "bRunOnFoot", property = "CheckedState", value = "Unchecked",
        }), "set", "set_component_property bRunOnFoot CheckedState=Unchecked");
        // The doc's A-step 4 writes HorizontalAlignment as a component property, but its B fragment
        // aligns the checkbox through Slot(HAlign_Left) - and in a VerticalBox the placement lives on
        // the slot, not on the widget's own HorizontalAlignment (which lays out the checkbox content).
        // Following the engine-correct form so both channels store the same thing.
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3, widget = "bRunOnFoot", property = "hAlign", value = "HAlign_Left",
        }), "set", "set_widget_slot_property bRunOnFoot hAlign=HAlign_Left");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "bRunOnFoot", property = "IsFocusable", value = true,
        }), "set", "set_component_property bRunOnFoot IsFocusable=true");
        // the B fragment also states the style's CheckBoxType; an object value merges member-wise
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "bRunOnFoot", property = "WidgetStyle",
            value = new { CheckBoxType = "CheckBox" },
        }), "set", "set_component_property bRunOnFoot WidgetStyle.CheckBoxType=CheckBox");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "bTriState", property = "CheckedState", value = "Undetermined",
        }), "set", "set_component_property bTriState CheckedState=Undetermined");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3, widget = "bTriState", property = "hAlign", value = "HAlign_Left",
        }), "set", "set_widget_slot_property bTriState hAlign=HAlign_Left");

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // The requirement documents name a bIsChecked property and a fourth state. Neither exists
        // in 5.0.3, so writing them must be refused rather than silently stored - asserted here so
        // the documents' error keeps failing loudly instead of being absorbed into the IR.
        var badProp = EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "bRunOnFoot", property = "bIsChecked", value = true,
        });
        ctx.AssertTrue(!GetBool(badProp, "set"),
            $"UCheckBox has no bIsChecked in 5.0.3 (the state is ECheckBoxState CheckedState), yet " +
            $"set_component_property accepted it for {a3}: {badProp.ToJsonString()}");

        // -- B-side: DSL --
        const string b3 = "/Game/Tests/UE5_0/Umg_Check1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Check1_B");
        VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a3, b3, "bRunOnFoot");
    }

    // =====================================================================
    // Q4: Slider - range, step, orientation and colours
    // =====================================================================

    private static void BuildQ4_SliderRangeAndStep(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Slider1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4,
            parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Slider1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "HorizontalBox", name = "Root",
        }), "added", "add_widget_child HorizontalBox Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "TextBlock", name = "VolLabel", parent = "Root",
        }), "added", "add_widget_child TextBlock VolLabel under Root");
        SetWidgetText(ctx, a4, "VolLabel", "UmgSlider1", "Volume");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "Slider", name = "VolumeSlider", parent = "Root",
        }), "added", "add_widget_child Slider VolumeSlider under Root");

        foreach ((string property, object value) in new (string, object)[]
        {
            ("Value", 0.8),
            ("MinValue", 0.0),
            ("MaxValue", 1.0),
            ("StepSize", 0.05),
            ("Orientation", "Orient_Horizontal"),
            ("MouseUsesStep", true),
            ("Locked", false),
            // the B fragment states these too; written here so both channels store the same widget
            ("IndentHandle", true),
            ("RequiresControllerLock", false),
            ("IsFocusable", true),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a4, component = "VolumeSlider", property, value,
            }), "set", $"set_component_property VolumeSlider {property}={value}");
        }

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4,
            component = "VolumeSlider",
            property = "SliderBarColor",
            value = "(R=0.1,G=0.6,B=0.2,A=1)",
        }), "set", "set_component_property VolumeSlider SliderBarColor");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4,
            component = "VolumeSlider",
            property = "SliderHandleColor",
            value = "(R=1,G=1,B=1,A=1)",
        }), "set", "set_component_property VolumeSlider SliderHandleColor");

        // B gives the slider Slot(fill: 1f); a box slot size is the pair sizeRule + sizeValue, so it
        // is written as one whole-slot object rather than two single-key calls
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a4, widget = "VolumeSlider",
            properties = new { sizeRule = "Fill", sizeValue = 1.0 },
        }), "set", "set_widget_slot_property VolumeSlider sizeRule=Fill sizeValue=1");

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);   // A-side self baseline
        // The bar colour is a struct, so it reads back as {r,g,b,a} under the engine's own key
        // (sliderBarColor, not the documents' barColor). The write above asserts the command accepted
        // it, and the cross-channel comparison below asserts both channels stored the same colour -
        // which is the question's judgement without guessing the struct's JSON spelling.

        // -- B-side: DSL --
        const string b4 = "/Game/Tests/UE5_0/Umg_Slider1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Slider1_B");
        VerifyIrSnapshot(ctx, b4);       // B-side self baseline
        VerifyIrSnapshot(ctx, a4, b4);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a4, b4, "VolumeSlider");
    }
}
