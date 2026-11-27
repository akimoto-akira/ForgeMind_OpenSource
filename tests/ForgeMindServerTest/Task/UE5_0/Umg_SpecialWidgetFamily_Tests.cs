// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 139 - UMG Special Widget Family (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - special widget family"
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class": InputKeySelector / SafeZone / CircularThrobber / Throbber /
//     ExpandableArea / MenuAnchor / DynamicEntryBox / Viewport / NativeWidgetHost each resolve to
//     one UClass; FInputChord / FSlateBrush / FTextBlockStyle / FSlateFontInfo also resolve.
//   * Engine source (UE 5.0.3): InputKeySelector.h:40-71, SafeZone.h:54-66,
//     CircularThrobber.h:30-45, Throbber.h:27-39, ExpandableArea.h:32-104,
//     MenuAnchor.h:37-61, DynamicEntryBox.h:63-89, Viewport.h:232, NativeWidgetHost.h:16-38.
//   * ExpandableArea.h has no hasToggle (the doc itself flags that requirement-doc error).
//   * SlateEnums.h:213-253 - all EMenuPlacement values carry the MenuPlacement_ prefix.
//   * UNativeWidgetHost has no content UPROPERTY; Q6 asserts only that the host exists in the tree.
//   * Slot-argument ruling (A-side steps win, the same one No. 133 applied): the step lists never
//     write any slot field, so the DSL here uses bare Slot() everywhere except where the A side
//     carries the matching write - Q1's InteractKey add states sizeRule=Fill, and only that one
//     keeps Slot(fill: 1f). The doc's Slot(Padding(0,0,12,0)) / align: TopRight / align+fill /
//     align+Anchor fragments described slots the steps never authored; the doc's Canvas
//     "fill: 1f" would additionally be refused (INVALID_SLOT_ALIGN - filling a canvas cell is an
//     anchor statement, not an alignment value).
//
// Mis-touch comparison (VerifyIrSnapshot) on every constructed asset - Q1..Q6 A and B sides plus
// the Q5 menu-content and Q6 entry-list prerequisite assets: inserted per user instruction
// 2026-11-24; baselines persist under TestRuns/{engine version}/ and are created on the first
// run. Coverage is the construction flags plus the cross-channel IR comparison; what the asset
// should contain is the user's visual call (collaboration spec section 2).
// =========================================================================

public sealed class Umg_SpecialWidgetFamily : ITestCase
{
    public string Name => "UMG Special Widget Family (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 139;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_InputKeySelector(ctx);
        BuildQ2_SafeZone(ctx);
        BuildQ3_Throbbers(ctx);
        BuildQ4_ExpandableArea(ctx);
        BuildQ5_MenuAnchor(ctx);
        BuildQ6_DynamicEntryBoxViewportNativeHost(ctx);

        await Task.CompletedTask;
    }

    // Q1: InputKeySelector - editable surface is the TextStyle / Margin / NoKeySpecifiedText
    //     family; SelectedKey itself is BlueprintReadOnly (no EditAnywhere), invisible in the
    //     Details panel and set at runtime through SetSelectedKey, so neither channel writes it.
    private static void BuildQ1_InputKeySelector(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_KeySel1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_KeySel1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "HorizontalBox", name = "Root",
        }), "added", "add_widget_child HorizontalBox Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "ActionLabel", parent = "Root",
        }), "added", "add_widget_child TextBlock ActionLabel");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "ActionLabel", property = "Text",
            value = new { @namespace = "UmgKeySel1", key = "ActionLabel", source = "Interact" },
        }), "set", "set_component_property ActionLabel Text");
        // The B fragment gives this widget a fill slot - a box size is the pair sizeRule +
        // sizeValue, which only add_widget_child's slot object can carry (129's AddLeaf idiom).
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "InputKeySelector", name = "InteractKey", parent = "Root",
            slot = new { sizeRule = "Fill", sizeValue = 1.0 },
        }), "added", "add_widget_child InputKeySelector InteractKey with fill slot");
        foreach ((string property, object value) in new (string, object)[]
        {
            ("bAllowModifierKeys", true),
            ("bAllowGamepadKeys", false),
            ("KeySelectionText", new { @namespace = "UmgKeySel1", key = "KeySelectionText", source = "Press new key" }),
            ("NoKeySpecifiedText", new { @namespace = "UmgKeySel1", key = "NoKeySpecifiedText", source = "Press a key" }),
            ("Margin", new { left = 4.0, top = 4.0, right = 4.0, bottom = 4.0 }),
            ("TextStyle", new { Font = new { Size = 14 } }),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a1, component = "InteractKey", property, value,
            }), "set", $"set_component_property InteractKey {property}");
        }

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);

        const string b1 = "/Game/Tests/UE5_0/Umg_KeySel1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_KeySel1_B");
        VerifyIrSnapshot(ctx, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "InteractKey");
    }

    // Q2: SafeZone - four Pad* flags on the widget itself, single content child.
    private static void BuildQ2_SafeZone(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Safe1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Safe1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "SafeZone", name = "Root",
        }), "added", "add_widget_child SafeZone Root");
        foreach ((string property, bool value) in new (string, bool)[]
        {
            ("PadLeft", true), ("PadRight", true), ("PadTop", false), ("PadBottom", true),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a2, component = "Root", property, value,
            }), "set", $"set_component_property Root {property}={value}");
        }
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "HorizontalBox", name = "HUDRow", parent = "Root",
        }), "added", "add_widget_child HorizontalBox HUDRow");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "TextBlock", name = "ScoreText", parent = "HUDRow",
        }), "added", "add_widget_child TextBlock ScoreText");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "ScoreText", property = "Text",
            value = new { @namespace = "UmgSafe1", key = "ScoreText", source = "Score: 0" },
        }), "set", "set_component_property ScoreText Text");

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);

        const string b2 = "/Game/Tests/UE5_0/Umg_Safe1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Safe1_B");
        VerifyIrSnapshot(ctx, b2);
        ExpectSameWidgetIr(ctx, a2, b2, "Root");
    }

    // Q3: CircularThrobber and Throbber - the two animation families side by side.
    private static void BuildQ3_Throbbers(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Throb1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Throb1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "Overlay", name = "Root",
        }), "added", "add_widget_child Overlay Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "CircularThrobber", name = "Spinner", parent = "Root",
        }), "added", "add_widget_child CircularThrobber Spinner");
        foreach ((string property, object value) in new (string, object)[]
        {
            ("NumberOfPieces", 8),
            ("Period", 0.6),
            ("bEnableRadius", true),
            ("Radius", 24.0),
            ("Image", "(ResourceObject=/Game/Tests/UE5_0/T_Piece,ImageSize=(X=12,Y=12),DrawAs=Image)"),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a3, component = "Spinner", property, value,
            }), "set", $"set_component_property Spinner {property}");
        }
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "Throbber", name = "LinearSpinner", parent = "Root",
        }), "added", "add_widget_child Throbber LinearSpinner");
        foreach ((string property, bool value) in new (string, bool)[]
        {
            ("bAnimateHorizontally", true),
            ("bAnimateVertically", false),
            ("bAnimateOpacity", false),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a3, component = "LinearSpinner", property, value,
            }), "set", $"set_component_property LinearSpinner {property}={value}");
        }

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);

        const string b3 = "/Game/Tests/UE5_0/Umg_Throb1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Throb1_B");
        VerifyIrSnapshot(ctx, b3);
        ExpectSameWidgetIr(ctx, a3, b3, "Spinner");
        ExpectSameWidgetIr(ctx, a3, b3, "LinearSpinner");
    }

    // Q4: ExpandableArea - named content lives on HeaderContent / BodyContent object properties.
    private static void BuildQ4_ExpandableArea(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Expand1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Expand1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "ExpandableArea", name = "Options", parent = "Root",
        }), "added", "add_widget_child ExpandableArea Options");
        foreach ((string property, object value) in new (string, object)[]
        {
            ("bIsExpanded", true),
            ("MaxHeight", 400.0),
            ("HeaderPadding", new { left = 8.0, top = 4.0, right = 8.0, bottom = 4.0 }),
            ("AreaPadding", new { left = 8.0, top = 8.0, right = 8.0, bottom = 8.0 }),
            ("BorderBrush", "(DrawAs=Border,Margin=(Left=4,Top=4,Right=4,Bottom=4))"),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a4, component = "Options", property, value,
            }), "set", $"set_component_property Options {property}");
        }
        // ExpandableArea is not a panel (UWidget + INamedSlotInterface): its content hangs
        // off the named Header / Body slots, so each attach names its contentSlot - the
        // bridge refuses a plain parent attach on a named-content host.
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "TextBlock", name = "AreaTitle", parent = "Options", contentSlot = "Header",
        }), "added", "add_widget_child TextBlock AreaTitle into Options.Header");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "VerticalBox", name = "AreaBody", parent = "Options", contentSlot = "Body",
        }), "added", "add_widget_child VerticalBox AreaBody into Options.Body");

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);

        const string b4 = "/Game/Tests/UE5_0/Umg_Expand1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Expand1_B");
        VerifyIrSnapshot(ctx, b4);
        ExpectSameWidgetIr(ctx, a4, b4, "Options");
    }

    // Q5: MenuAnchor - EMenuPlacement values really carry the MenuPlacement_ prefix.
    private static void BuildQ5_MenuAnchor(TestContext ctx)
    {
        const string menu = "/Game/Tests/UE5_0/Umg_ContextMenu";
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = menu, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_ContextMenu");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = menu, @class = "TextBlock", name = "MenuText",
        }), "added", "add_widget_child TextBlock MenuText");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = menu, component = "MenuText", property = "Text",
            value = new { @namespace = "UmgMenu1", key = "MenuText", source = "Options" },
        }), "set", "set_component_property MenuText Text");
        CompileAndSave(ctx, menu);
        VerifyIrSnapshot(ctx, menu);

        const string a5 = "/Game/Tests/UE5_0/Umg_Menu1_A";
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a5, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Menu1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "MenuAnchor", name = "Anchor", parent = "Root",
        }), "added", "add_widget_child MenuAnchor Anchor");
        foreach ((string property, object value) in new (string, object)[]
        {
            ("MenuClass", menu),
            ("Placement", "MenuPlacement_BelowAnchor"),
            ("bFitInWindow", true),
            ("UseApplicationMenuStack", false),
            ("ShouldDeferPaintingAfterWindowContent", false),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a5, component = "Anchor", property, value,
            }), "set", $"set_component_property Anchor {property}");
        }
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "Button", name = "AnchorButton", parent = "Anchor",
        }), "added", "add_widget_child Button AnchorButton under Anchor");

        CompileAndSave(ctx, a5);
        VerifyIrSnapshot(ctx, a5);

        // A bare button: the doc's step 8 adds AnchorButton alone, with no content text inside
        // it, so the DSL does not restate an AnchorText the A side never authored (the
        // A-side-steps ruling). The comment stays OUTSIDE the DSL block: the text scanner reads
        // the block without comment awareness, and a comma inside a comment splits the initializer
        // into fragments that swallow the entry following them (measured in TestRuns/20261124_1658:
        // the Content line was glued to a comment fragment and FM1003 ignored it, so the child
        // widget never reached the bridge).
        const string b5 = "/Game/Tests/UE5_0/Umg_Menu1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_Menu1_B");
        VerifyIrSnapshot(ctx, b5);
        ExpectSameWidgetIr(ctx, a5, b5, "Anchor");
    }

    // Q6: DynamicEntryBox, Viewport, NativeWidgetHost - widgets absent from the requirement list.
    private static void BuildQ6_DynamicEntryBoxViewportNativeHost(TestContext ctx)
    {
        // The entry asset DynamicEntryBox points at has to exist before EntryWidgetClass is
        // written: a reference the bridge cannot resolve is refused (and rightly so - a class
        // picker in the designer cannot pick an asset that is not there either). Built first,
        // the same order Q5 builds its Umg_ContextMenu before MenuClass references it.
        // Own asset, not the Umg_ListEntry template of case 135: that template is a Border-rooted
        // ListView entry with no text and carries its own frozen baseline under that path, while
        // this question builds a bare TextBlock entry with text - one path cannot hold both
        // shapes. Separate paths keep both cases runnable in the same editor session.
        const string entryAsset = "/Game/Tests/UE5_0/Umg_Dyn1_Entry";
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = entryAsset, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Dyn1_Entry");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = entryAsset, @class = "TextBlock", name = "EntryText",
        }), "added", "add_widget_child TextBlock EntryText");
        SetWidgetText(ctx, entryAsset, "EntryText", "UmgListEntry", "Entry");
        CompileAndSave(ctx, entryAsset);
        VerifyIrSnapshot(ctx, entryAsset);

        const string a6 = "/Game/Tests/UE5_0/Umg_Dyn1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a6, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Dyn1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a6, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a6, @class = "DynamicEntryBox", name = "Entries", parent = "Root",
        }), "added", "add_widget_child DynamicEntryBox Entries");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a6, component = "Entries", property = "EntryWidgetClass",
            value = "/Game/Tests/UE5_0/Umg_Dyn1_Entry",
        }), "set", "set_component_property Entries EntryWidgetClass");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a6, component = "Entries", property = "NumDesignerPreviewEntries", value = 3,
        }), "set", "set_component_property Entries NumDesignerPreviewEntries=3");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a6, @class = "Viewport", name = "SceneView", parent = "Root",
        }), "added", "add_widget_child Viewport SceneView");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a6, component = "SceneView", property = "BackgroundColor",
            value = "(R=0.02,G=0.02,B=0.02,A=1)",
        }), "set", "set_component_property SceneView BackgroundColor");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a6, @class = "NativeWidgetHost", name = "NativeSlot", parent = "Root",
        }), "added", "add_widget_child NativeWidgetHost NativeSlot");

        CompileAndSave(ctx, a6);
        VerifyIrSnapshot(ctx, a6);

        const string b6 = "/Game/Tests/UE5_0/Umg_Dyn1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b6 }),
            "saved", "save_asset Umg_Dyn1_B");
        VerifyIrSnapshot(ctx, b6);
        ExpectSameWidgetIr(ctx, a6, b6, "Entries");
        ExpectSameWidgetIr(ctx, a6, b6, "NativeSlot");
    }
}
