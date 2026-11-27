// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 143 - UMG Text Widgets (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - text widgets"
//             (Tasks/UE_5.0UMG/UMG-TextWidgets.md)
//
// Verification chain (spec section 6, done before writing):
//   * Engine source (UE 5.0.3): TextBlock.h - Text 119, Font (FSlateFontInfo) 135,
//     ShadowOffset 143, MinDesiredWidth 155, TextTransformPolicy 167,
//     TextOverflowPolicy 171; TextWidgetTypes.h - Justification 89, AutoWrapText 97
//     (UTextLayoutWidget, reached through reflection up the parent chain).
//   * RichTextBlock.h - Text 192, TextStyleSet (UDataTable) 196,
//     DecoratorClasses (TArray<TSubclassOf>) 200, bOverrideDefaultStyle 204,
//     DefaultTextStyleOverride (FTextBlockStyle) 208, MinDesiredWidth 212.
//   * EditableText.h - Text 36, HintText 46, WidgetStyle (FEditableTextStyle) 54,
//     IsReadOnly 82, IsPassword 86, MinimumDesiredWidth 90, AllowContextMenu 114,
//     KeyboardType 118, VirtualKeyboardTrigger 125; MultiLineEditableText.h - Text 32,
//     HintText 36, WidgetStyle (FTextBlockStyle) 45, bIsReadOnly 49.
//   * Enums: ETextOverflowPolicy { Clip, Ellipsis } (SlateTypes.h:76-83),
//     ETextTransformPolicy { None, ToLower, ToUpper } (:295-305),
//     EVirtualKeyboardType { Default, Number, Web, Email, Password, AlphaNumeric }
//     (SlateWrapperTypes.h:171-182), EVirtualKeyboardTrigger { OnFocusByPointer,
//     OnAllFocusEvents } (ISlateEditableTextWidget.h:54-61), ETextJustify { Left,
//     Center, Right } (TextLayout.h:25-35).
//   * FSlateFontInfo Size (int32) / LetterSpacing (int32) (SlateFontInfo.h:160-165);
//     FEditableTextBoxStyle { BackgroundImageNormal/Hovered/Focused/ReadOnly, Padding,
//     Font, ForegroundColor, BackgroundColor, ReadOnlyForegroundColor,
//     FocusedForegroundColor, HScrollBarPadding, VScrollBarPadding, ScrollBarStyle }
//     (SlateTypes.h:925-1010).
//
// Doc/engine divergences (the engine form wins):
//   * WrappingWidth does not exist anywhere in the 5.0 UMG component headers - the
//     doc's question 2 step 4 and its DSL key are dropped (the Details-search ruling:
//     an attribute the designer cannot reach does not go into a case).
//   * Question 3's TextStyleSet needs a UDataTable asset with RichTextStyleRow rows and
//     DecoratorClasses needs concrete decorator classes; no StarterContent asset provides
//     either, so both fields stay out and the question pins the remaining RichTextBlock
//     surface (Text / bOverrideDefaultStyle / DefaultTextStyleOverride / MinDesiredWidth).
//   * FText properties (Text, HintText) are authored as the three-part object on both
//     channels - a bare string is refused for an FText property (the same bridge rule
//     SetWidgetText documents). The doc's EditableText `Text = ""` step is dropped: an
//     empty source has no localization identity.
//   * Mis-touch comparison (VerifyIrSnapshot) was inserted here on the user's
//     instruction (spec section 9); it covers all five questions on both channels.
// =========================================================================

public sealed class Umg_TextWidgets : ITestCase
{
    public string Name => "UMG Text Widgets (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 143;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_TextBlockFontColorJustify(ctx);
        BuildQ2_TextBlockWrapOverflowShadow(ctx);
        BuildQ3_RichTextBlockStyleOverride(ctx);
        BuildQ4_EditableTextHintReadOnlyKeyboard(ctx);
        BuildQ5_MultiLineAndBoxStyles(ctx);

        await Task.CompletedTask;
    }

    // Q1: text, whole FSlateFontInfo, color, justification.
    private static void BuildQ1_TextBlockFontColorJustify(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Text1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Text1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "HPText", parent = "Root",
        }), "added", "add_widget_child TextBlock HPText");
        SetWidgetText(ctx, a1, "HPText", "UmgText1", "HP: 100");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "HPText", property = "Font",
            value = "(Size=20,LetterSpacing=1)",
        }), "set", "set_component_property HPText Font=(Size=20,LetterSpacing=1)");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "HPText", property = "ColorAndOpacity",
            // FSlateColor carries SpecifiedColor + ColorUseRule, so a bare (R=..) token is not
            // a valid ImportText for it - the color rides inside SpecifiedColor
            value = "(SpecifiedColor=(R=1.0,G=0.2,B=0.2,A=1.0))",
        }), "set", "set_component_property HPText ColorAndOpacity");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "HPText", property = "Justification", value = "Center",
        }), "set", "set_component_property HPText Justification=Center");

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);

        const string b1 = "/Game/Tests/UE5_0/Umg_Text1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Text1_B");
        VerifyIrSnapshot(ctx, b1);
        VerifyIrSnapshot(ctx, a1, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "HPText");
    }

    // Q2: wrap from the base class, the two policy enums, shadow pair, min width.
    private static void BuildQ2_TextBlockWrapOverflowShadow(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Text2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Text2_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "TextBlock", name = "Body", parent = "Root",
        }), "added", "add_widget_child TextBlock Body");
        SetWidgetText(ctx, a2, "Body", "UmgText2",
            "A long paragraph that has to wrap inside the dialogue box");
        foreach ((string property, object value) in new (string, object)[]
        {
            ("AutoWrapText", true),
            ("TextOverflowPolicy", "Ellipsis"),
            ("TextTransformPolicy", "ToUpper"),
            ("ShadowOffset", new { x = 2.0, y = 2.0 }),
            ("ShadowColorAndOpacity", "(R=0,G=0,B=0,A=0.8)"),
            ("MinDesiredWidth", 64.0),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a2, component = "Body", property, value,
            }), "set", $"set_component_property Body {property}");
        }

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);

        const string b2 = "/Game/Tests/UE5_0/Umg_Text2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Text2_B");
        VerifyIrSnapshot(ctx, b2);
        VerifyIrSnapshot(ctx, a2, b2);
        ExpectSameWidgetIr(ctx, a2, b2, "Body");
    }

    // Q3: RichTextBlock - the fields that need no external DataTable asset.
    private static void BuildQ3_RichTextBlockStyleOverride(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Rich1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Rich1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "RichTextBlock", name = "Dialogue", parent = "Root",
        }), "added", "add_widget_child RichTextBlock Dialogue");
        SetWidgetText(ctx, a3, "Dialogue", "UmgRich1", "<Speech>Hello traveler</Speech>");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Dialogue", property = "bOverrideDefaultStyle", value = true,
        }), "set", "set_component_property Dialogue bOverrideDefaultStyle=true");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Dialogue", property = "DefaultTextStyleOverride",
            value = "(Font=(Size=18))",
        }), "set", "set_component_property Dialogue DefaultTextStyleOverride Font.Size=18");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Dialogue", property = "MinDesiredWidth", value = 100.0,
        }), "set", "set_component_property Dialogue MinDesiredWidth=100");

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);

        const string b3 = "/Game/Tests/UE5_0/Umg_Rich1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Rich1_B");
        VerifyIrSnapshot(ctx, b3);
        VerifyIrSnapshot(ctx, a3, b3);
        ExpectSameWidgetIr(ctx, a3, b3, "Dialogue");
    }

    // Q4: EditableText - hint, read-only and password flags, keyboard surface.
    private static void BuildQ4_EditableTextHintReadOnlyKeyboard(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Edit1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Edit1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "EditableText", name = "NameInput", parent = "Root",
        }), "added", "add_widget_child EditableText NameInput");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4, component = "NameInput", property = "HintText",
            value = new { @namespace = "UmgEdit1", key = "NameInput", source = "Enter player name" },
        }), "set", "set_component_property NameInput HintText three-part FText");
        foreach ((string property, object value) in new (string, object)[]
        {
            ("IsReadOnly", false),
            ("IsPassword", false),
            ("MinimumDesiredWidth", 180.0),
            ("KeyboardType", "AlphaNumeric"),
            ("VirtualKeyboardTrigger", "OnAllFocusEvents"),
            ("AllowContextMenu", true),
            ("Justification", "Left"),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a4, component = "NameInput", property, value,
            }), "set", $"set_component_property NameInput {property}");
        }

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);

        const string b4 = "/Game/Tests/UE5_0/Umg_Edit1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Edit1_B");
        VerifyIrSnapshot(ctx, b4);
        VerifyIrSnapshot(ctx, a4, b4);
        ExpectSameWidgetIr(ctx, a4, b4, "NameInput");
    }

    // Q5: MultiLineEditableText (FTextBlockStyle), EditableTextBox
    // (FEditableTextBoxStyle) and MultiLineEditableTextBox - the box widgets the
    // requirement list leaves out.
    private static void BuildQ5_MultiLineAndBoxStyles(TestContext ctx)
    {
        const string a5 = "/Game/Tests/UE5_0/Umg_Edit2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a5, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Edit2_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "MultiLineEditableText", name = "Notes", parent = "Root",
        }), "added", "add_widget_child MultiLineEditableText Notes");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "Notes", property = "Text",
            value = new { @namespace = "UmgEdit2", key = "Notes", source = "Line one" },
        }), "set", "set_component_property Notes Text three-part FText");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "Notes", property = "HintText",
            value = new { @namespace = "UmgEdit2", key = "NotesHint", source = "Type notes here" },
        }), "set", "set_component_property Notes HintText three-part FText");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "Notes", property = "bIsReadOnly", value = false,
        }), "set", "set_component_property Notes bIsReadOnly=false");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "Notes", property = "WidgetStyle",
            // FTextBlockStyle.ColorAndOpacity is an FSlateColor: nest under SpecifiedColor
            value = "(Font=(Size=14),ColorAndOpacity=(SpecifiedColor=(R=1,G=1,B=1,A=1)))",
        }), "set", "set_component_property Notes WidgetStyle FTextBlockStyle");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "EditableTextBox", name = "SearchBox", parent = "Root",
        }), "added", "add_widget_child EditableTextBox SearchBox");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "SearchBox", property = "HintText",
            value = new { @namespace = "UmgEdit2", key = "SearchBox", source = "Search" },
        }), "set", "set_component_property SearchBox HintText three-part FText");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "SearchBox", property = "IsReadOnly", value = false,
        }), "set", "set_component_property SearchBox IsReadOnly=false");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "SearchBox", property = "WidgetStyle",
            value = "(Padding=(Left=4,Top=4,Right=4,Bottom=4),Font=(Size=14))",
        }), "set", "set_component_property SearchBox WidgetStyle FEditableTextBoxStyle");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "MultiLineEditableTextBox", name = "DescBox", parent = "Root",
        }), "added", "add_widget_child MultiLineEditableTextBox DescBox");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "DescBox", property = "Text",
            value = new { @namespace = "UmgEdit2", key = "DescBox", source = "Long description" },
        }), "set", "set_component_property DescBox Text three-part FText");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "DescBox", property = "bIsReadOnly", value = false,
        }), "set", "set_component_property DescBox bIsReadOnly=false");

        CompileAndSave(ctx, a5);

        // the doc's readback step: the three widget types survive as themselves
        var children = EditorCall(ctx, "list_widget_children", new { path = a5 });
        StepOk(ctx, children, "found", "list_widget_children Umg_Edit2_A");
        string childText = children.ToJsonString();
        foreach (string widgetType in new[] { "MultiLineEditableText", "EditableTextBox", "MultiLineEditableTextBox" })
        {
            ctx.AssertTrue(childText.Contains(widgetType, StringComparison.Ordinal),
                $"list_widget_children Umg_Edit2_A: no {widgetType} entry in the tree");
        }

        VerifyIrSnapshot(ctx, a5);

        const string b5 = "/Game/Tests/UE5_0/Umg_Edit2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_Edit2_B");
        VerifyIrSnapshot(ctx, b5);
        VerifyIrSnapshot(ctx, a5, b5);
        ExpectSameWidgetIr(ctx, a5, b5, "Notes");
        ExpectSameWidgetIr(ctx, a5, b5, "SearchBox");
    }
}
