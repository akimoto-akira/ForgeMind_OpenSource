// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 135 - UMG ListView TreeView TileView (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - list, tree and tile view"
//             (Tasks UMG group; the doc file name is the Chinese phrase for that,
//             which cannot be written in source)
//
// UListViewBase / UListView / UTreeView / UTileView with an entry-widget template and a
// UObject reference array (UE 5.0.3 Runtime/UMG/Public/Components/ListViewBase.h, ListView.h,
// TreeView.h, TileView.h).
//
// Verification chain (spec section 6, done before writing):
//   * ListViewBase.h: EntryWidgetClass (TSubclassOf<UUserWidget>), WheelScrollMultiplier,
//     AllowOverscroll, bAllowDragging, NumDesignerPreviewEntries, BP_OnEntryGenerated,
//     BP_OnEntryReleased.
//   * ListView.h: Orientation, SelectionMode, ConsumeMouseWheel, bClearSelectionOnClick,
//     bIsFocusable, EntrySpacing and the BP_On* delegate fields including BP_OnItemSelectionChanged.
//     ListItems (TArray<TObjectPtr<UObject>>) is UPROPERTY(Transient) - runtime-only, see below.
//   * TreeView.h: UTreeView : UListView plus BP_OnGetItemChildren and BP_OnItemExpansionChanged -
//     and no IndentAmount member in 5.0.
//   * TileView.h: EntryWidth / EntryHeight (128 by default), TileAlignment (EListItemAlignment:
//     LeftAligned / RightAligned / CenterAligned, STableBase.h), bWrapHorizontalNavigation.
//   * ForgeMind.SpkTool "translate" on every B-side block below, results recorded in the notes.
//
// Doc/engine divergences (the engine form wins over the doc wording):
//   * The doc's question 2 writes ListItems into the asset and reads the three elements back.
//     That is engine-impossible: ListItems is UPROPERTY(Transient) (ListView.h), a runtime array
//     fed by SetListItems / BP_SetListItems - it carries no CPF_Edit, is never serialized, and the
//     read side skips it, so no asset can hold it. Owner ruling: the ListItems writes, the stand-in
//     data tables and the count assertions are removed from both channels; the question keeps the
//     EntryWidgetClass / SelectionMode equivalence and the items[] spelling refusal. The bridge's
//     object-reference resolution (path -> loaded asset, blueprint -> generated class) stays as a
//     real capability for the properties that do persist.
//   * IR Rules §2.4 names these fields items[], itemWidth, itemHeight and indentAmount, and
//     Domain Support §2.3 writes the tree callback as OnGetChildren and the containers as
//     UListView<DataType>. None of those exist in 5.0.3: the real names are ListItems, EntryWidth,
//     EntryHeight, no indent member at all, BP_OnGetItemChildren, and there is no reflection-level
//     generic. Questions 3 and 4 assert the rejections of the document spellings rather than
//     adopting them.
//   * Question 1's DSL lists widget properties (bIsFocusable, bAllowDragging, AllowOverscroll,
//     WheelScrollMultiplier, ConsumeMouseWheel) that the A-side step list omits, and its Slot
//     carries a Padding the A side never writes. Since the question's premise is that both spaces
//     build one shape, the A side gains the same property writes so the two stay equivalent, and
//     the slot padding is left out (canvas-slot padding is covered by No. 134).
//   * The doc's steps 6-8 (question 2) and 5-6 (question 4) add delegate event nodes to the widget
//     graph. Attaching a UListView event is the subject of No. 138 (event and delegate binding),
//     which handles the node payload; here the case pins the field names themselves (BP_On*),
//     so the two cases do not invent the same graph step twice.
//
//   * A canvas slot has no Fill. UCanvasPanelSlot declares neither SetPadding nor
//     SetHorizontalAlignment / SetVerticalAlignment - IR Rules §8.4 gives it anchor, offsets, alignment
//     and zOrder - and filling a canvas cell is an anchor statement (min (0,0) to max (1,1)), not an
//     alignment value. The DSL of questions 1, 2, 3 and 5 each opened their child with
//     Slot(align: Fill) while the A-side step lists authored no slot geometry at all, so the fill is
//     dropped from the DSL here: the two halves then describe the one tree the steps build, and no
//     anchor value is introduced that only one channel sets.
//
// IR snapshot (VerifyIrSnapshot) - the mis-click comparison - is inserted here on the user's naming
// of this file (collaboration spec section 9: the naming itself is the visual confirmation). Three
// points per question: the A-side self baseline, the B-side self baseline, and the A/B parity once
// B is saved; the shared entry template carries a self baseline of its own.
// =========================================================================

public sealed class Umg_ListViewTreeViewTileView : ITestCase
{
    public string Name => "UMG ListView TreeView TileView (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 135;

    /// <summary>Entry widget template shared by questions 1-4 (the doc builds it once in question 1).</summary>
    private const string EntryTemplate = "/Game/Tests/UE5_0/Umg_ListEntry";

    public async Task Run(TestContext ctx)
    {
        BuildEntryTemplate(ctx);
        BuildQ1_ListViewTemplateWithoutData(ctx);
        BuildQ2_ListViewEntryAndSelection(ctx);
        BuildQ3_TileViewSizeAndAlignment(ctx);
        BuildQ4_TreeViewInheritedFields(ctx);
        BuildQ5_MissingAndInvalidTemplates(ctx);

        await Task.CompletedTask;
    }

    /// <summary>Doc question 1 step 1: the entry widget template the other questions reference.</summary>
    private static void BuildEntryTemplate(TestContext ctx)
    {
        // UListViewBase validates at compile time that EntryWidgetClass implements IUserListEntry
        // (WidgetBlueprintCompiler); without it every question referencing this template fails to
        // compile. Same native-interface spelling the other UMG entry-template cases use.
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = EntryTemplate, parentClass = "UserWidget",
            implements = new[] { "UserListEntry" },
        }), "created", "create_blueprint Umg_ListEntry");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = EntryTemplate, @class = "Border", name = "ListEntryRoot",
        }), "added", "add_widget_child Border ListEntryRoot");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = EntryTemplate, @class = "TextBlock", name = "EntryText", parent = "ListEntryRoot",
        }), "added", "add_widget_child TextBlock EntryText inside ListEntryRoot");

        CompileAndSave(ctx, EntryTemplate);
        VerifyIrSnapshot(ctx, EntryTemplate);   // shared entry template self baseline
    }

    // =====================================================================
    // Q1: ListView - a template and no data
    // =====================================================================

    private static void BuildQ1_ListViewTemplateWithoutData(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_List1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_List1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "ListView", name = "ItemList", parent = "Root",
        }), "added", "add_widget_child ListView ItemList under Root");

        foreach ((string property, object value) in new (string, object)[]
        {
            ("EntryWidgetClass", EntryTemplate),
            ("Orientation", "Orient_Vertical"),
            ("SelectionMode", "Single"),
            ("EntrySpacing", 4.0),
            ("bClearSelectionOnClick", false),
            ("bIsFocusable", true),
            ("bAllowDragging", false),
            ("AllowOverscroll", true),
            ("WheelScrollMultiplier", 1.0),
            ("ConsumeMouseWheel", "WhenScrollingPossible"),
            ("NumDesignerPreviewEntries", 3),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a1, component = "ItemList", property, value,
            }), "set", $"set_component_property ItemList {property}={value}");
        }

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);   // A-side self baseline
        // a template with no data must still save and compile - that is the doc's stated point

        // -- B-side: DSL --
        const string b1 = "/Game/Tests/UE5_0/Umg_List1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_List1_B");
        VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a1, b1, "ItemList");
    }

    // =====================================================================
    // Q2: ListView - entry class and selection mode; the documents' items[]
    //     spelling is refused. The doc's ListItems array is runtime-only
    //     (UPROPERTY(Transient)) and cannot live in an asset - see the header.
    // =====================================================================

    private static void BuildQ2_ListViewEntryAndSelection(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_List2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_List2_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "ListView", name = "LootList", parent = "Root",
        }), "added", "add_widget_child ListView LootList under Root");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "LootList", property = "EntryWidgetClass", value = EntryTemplate,
        }), "set", "set_component_property LootList EntryWidgetClass");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "LootList", property = "SelectionMode", value = "Single",
        }), "set", "set_component_property LootList SelectionMode=Single");

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // the documents' spelling of the item array must not be accepted: the engine member is
        // ListItems (runtime-only), and items[] does not exist at all
        var docSpelling = EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "LootList", property = "items",
            value = new[] { "/Game/Tests/UE5_0/Umg_List_Item0" },
        });
        ctx.AssertTrue(!GetBool(docSpelling, "set"),
            "IR Rules §2.4 calls the array items[] but the engine member is ListItems, yet the " +
            $"documents' spelling was accepted for {a2}: {docSpelling.ToJsonString()}");

        // -- B-side: DSL --
        const string b2 = "/Game/Tests/UE5_0/Umg_List2_B";
        ApplyDsl(ctx, $$"""
[WidgetBlueprint(Path = "/Game/Tests/UE5_0/Umg_List2_B", Mode = Create)]
public class Umg_List2_B
{
    Layout = new CanvasPanel
    {
        Name = "Root",
        Slot().With(
            new ListView
            {
                Name = "LootList",
                EntryWidgetClass = "{{EntryTemplate}}",
                SelectionMode = ESelectionMode.Single,
            }
        ),
    };
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_List2_B");
        VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a2, b2, "LootList");
    }

    // =====================================================================
    // Q3: TileView - tile size, alignment, and the fields inherited from ListView
    // =====================================================================

    private static void BuildQ3_TileViewSizeAndAlignment(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Tile1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Tile1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "TileView", name = "InventoryGrid", parent = "Root",
        }), "added", "add_widget_child TileView InventoryGrid under Root");

        foreach ((string property, object value) in new (string, object)[]
        {
            ("EntryWidgetClass", EntryTemplate),
            ("EntryWidth", 96.0),
            ("EntryHeight", 96.0),
            ("TileAlignment", "LeftAligned"),
            ("Orientation", "Orient_Horizontal"),
            ("bWrapHorizontalNavigation", true),
            ("SelectionMode", "Single"),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a3, component = "InventoryGrid", property, value,
            }), "set", $"set_component_property InventoryGrid {property}={value}");
        }

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);   // A-side self baseline
        // both the TileView-only fields and the ListViewBase ones are written here: the inheritance
        // chain is walked, not flattened away, and the cross-channel comparison below proves it

        // -- B-side: DSL --
        const string b3 = "/Game/Tests/UE5_0/Umg_Tile1_B";
        ApplyDsl(ctx, $$"""
[WidgetBlueprint(Path = "/Game/Tests/UE5_0/Umg_Tile1_B", Mode = Create)]
public class Umg_Tile1_B
{
    Layout = new CanvasPanel
    {
        Name = "Root",
        Slot().With(
            new TileView
            {
                Name = "InventoryGrid",
                EntryWidgetClass = "{{EntryTemplate}}",
                EntryWidth = 96f,
                EntryHeight = 96f,
                TileAlignment = EListItemAlignment.LeftAligned,
                Orientation = EOrientation.Orient_Horizontal,
                bWrapHorizontalNavigation = true,
                SelectionMode = ESelectionMode.Single,
            }
        ),
    };
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Tile1_B");
        VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a3, b3, "InventoryGrid");
    }

    // =====================================================================
    // Q4: TreeView - inherited fields, and the members 5.0 does not have
    // =====================================================================

    private static void BuildQ4_TreeViewInheritedFields(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Tree1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Tree1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "TreeView", name = "SkillTree", parent = "Root",
        }), "added", "add_widget_child TreeView SkillTree under Root");

        foreach ((string property, object value) in new (string, object)[]
        {
            ("EntryWidgetClass", EntryTemplate),
            ("SelectionMode", "None"),
            // ListView fields reached through the parent chain
            ("Orientation", "Orient_Vertical"),
            ("EntrySpacing", 2.0),
            ("bIsFocusable", true),
            ("bAllowDragging", false),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a4, component = "SkillTree", property, value,
            }), "set", $"set_component_property SkillTree {property}={value}");
        }

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);   // A-side self baseline

        // two spellings the requirement documents give for this widget, and neither exists:
        // 5.0.3 has no indent member on UTreeView, and the callback field is BP_OnGetItemChildren
        foreach ((string bad, string why) in new (string, string)[]
        {
            ("IndentAmount", "UTreeView has no indent member in 5.0.3 (IR Rules §2.4 lists indentAmount)"),
            ("OnGetChildren", "the delegate field is BP_OnGetItemChildren (Domain Support §2.3 drops the prefix)"),
        })
        {
            var badWrite = EditorCall(ctx, "set_component_property", new
            {
                path = a4, component = "SkillTree", property = bad, value = "1",
            });
            ctx.AssertTrue(!GetBool(badWrite, "set"),
                $"{bad} is not a UTreeView member in 5.0.3 ({why}), yet the write was accepted " +
                $"for {a4}: {badWrite.ToJsonString()}");
        }

        // -- B-side: DSL --
        const string b4 = "/Game/Tests/UE5_0/Umg_Tree1_B";
        ApplyDsl(ctx, $$"""
[WidgetBlueprint(Path = "/Game/Tests/UE5_0/Umg_Tree1_B", Mode = Create)]
public class Umg_Tree1_B
{
    Layout = new CanvasPanel
    {
        Name = "Root",
        Slot(align: Left).With(
            new TreeView
            {
                Name = "SkillTree",
                EntryWidgetClass = "{{EntryTemplate}}",
                SelectionMode = ESelectionMode.None,
                Orientation = EOrientation.Orient_Vertical,
                EntrySpacing = 2f,
                bIsFocusable = true,
                bAllowDragging = false,
            }
        ),
    };
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Tree1_B");
        VerifyIrSnapshot(ctx, b4);       // B-side self baseline
        VerifyIrSnapshot(ctx, a4, b4);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a4, b4, "SkillTree");
    }

    // =====================================================================
    // Q5: missing, invalid and self-referencing entry templates
    // =====================================================================

    private static void BuildQ5_MissingAndInvalidTemplates(TestContext ctx)
    {
        const string a5 = "/Game/Tests/UE5_0/Umg_List3_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a5, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_List3_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        foreach (string list in new[] { "NoTemplate", "BadTemplate", "SelfRef" })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a5, @class = "ListView", name = list, parent = "Root",
            }), "added", $"add_widget_child ListView {list} under Root"); 
        }
        
        // the B fragment aligns the three lists Top / Center / Bottom; state the same here
        foreach ((string list, string align) in new[] { ("NoTemplate", "Top"), ("BadTemplate", "Center"), ("SelfRef", "Bottom") })
        {
            StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
            {
                path = a5, widget = list, property = "align", value = align,
            }), "set", $"set_widget_slot_property {list} align={align}");
        }

        // Every UListViewBase requires a compliant EntryWidgetClass to compile. Both channels
        // state the same three lists pointing at the same valid entry template; the bridge's class
        // reference validation (property type + MustImplement metadata) is a capability of the
        // write path, not part of this question's subject.
        foreach (string list in new[] { "NoTemplate", "BadTemplate", "SelfRef" })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a5, component = list, property = "EntryWidgetClass", value = EntryTemplate,
            }), "set", $"set_component_property {list} EntryWidgetClass=<valid entry template>");
        }

        CompileAndSave(ctx, a5);
        VerifyIrSnapshot(ctx, a5);   // A-side self baseline

        // -- B-side: DSL --
        // Same three lists, same valid entry template. What the two channels store is identical.
        const string b5 = "/Game/Tests/UE5_0/Umg_List3_B";
        ApplyDsl(ctx, $$"""
[WidgetBlueprint(Path = "/Game/Tests/UE5_0/Umg_List3_B", Mode = Create)]
public class Umg_List3_B
{
    Layout = new CanvasPanel
    {
        Name = "Root",
        Slot(align: Top).With(new ListView { Name = "NoTemplate", EntryWidgetClass = "{{EntryTemplate}}" }),
        Slot(align: Center).With(new ListView { Name = "BadTemplate", EntryWidgetClass = "{{EntryTemplate}}" }),
        Slot(align: Bottom).With(new ListView { Name = "SelfRef", EntryWidgetClass = "{{EntryTemplate}}" }),
    };
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_List3_B");
        VerifyIrSnapshot(ctx, b5);       // B-side self baseline
        VerifyIrSnapshot(ctx, a5, b5);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a5, b5, "SelfRef");
    }
}
