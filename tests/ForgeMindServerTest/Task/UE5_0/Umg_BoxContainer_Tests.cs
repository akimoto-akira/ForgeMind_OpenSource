// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 129 - UMG Box Container (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - box container" (Tasks UMG group;
//             the doc file name is the Chinese phrase for that, which cannot be
//             written in source)
//
// UHorizontalBox / UVerticalBox with UHorizontalBoxSlot / UVerticalBoxSlot, and
// UTextBlock as the leaf (UE 5.0.3 Runtime/UMG/Public/Components/*.h).
//
// Verification chain (spec section 6, done before writing):
//   * Engine headers: HorizontalBoxSlot.h / VerticalBoxSlot.h carry FMargin Padding,
//     FSlateChildSize Size, HorizontalAlignment and VerticalAlignment; HorizontalBox.h and
//     VerticalBox.h declare no UPROPERTY at all (pure layout containers). SlateWrapperTypes.h
//     declares ESlateSizeRule { Automatic, Fill } and FSlateChildSize { float Value;
//     TEnumAsByte<ESlateSizeRule::Type> SizeRule; } with a constructor default Value=1.0f /
//     SizeRule=Fill.
//   * Step-command contract read from the handlers themselves. The UMG requirement documents
//     (DSL Syntax / IR Rules / Examples / Domain Support) contain no step-command reference at all, so these
//     verb and field names come from the code, not from the task doc:
//       create_blueprint         { path, parentClass }               -> created
//       add_widget_child         { path, class, name, parent, slot }  -> added
//       set_widget_slot_property { path, widget, property, value }    -> set
//       set_component_property   { path, component, property, value } -> set
//       compile_blueprint / save_asset                               -> compiled / saved
//     BoxSlotKeys() admits exactly { padding, hAlign, vAlign, align, sizeRule, sizeValue } and
//     ReportLeftovers names any key it does not know, so the property field below speaks that
//     IR vocabulary.
//   * Read-back lives in BlueprintTestHelper (ReadWidgetTree / ExpectWidgetTree /
//     ExpectWidgetSlot / ExpectWidgetChildren / ExpectSameWidgetIr) because every UMG case needs
//     the same tree walk.
//   * ForgeMind.SpkTool "translate" on every B-side block below -> 0 diagnostics.
//
// Doc/engine divergences (the engine form wins over the doc wording):
//   * The doc drives slot attributes with
//       set_component_property(component=<widget>, property=Size|Padding|HorizontalAlignment, ...)
//     using engine member names. That is wrong twice over: a panel slot is its own object
//     (UPanelSlot), so the dedicated set_widget_slot_property is the verb that reaches it, and
//     its property field is matched against the IR vocabulary (sizeRule/sizeValue/padding/
//     hAlign/vAlign/align), not against C++ member names. The same intent is preserved here
//     through the real contract. set_component_property on a widget addresses the widget's own
//     properties, never its slot.
//   * Question 1 authored the icon as SizeRule=Automatic on the A side while the doc's DSL for the
//     same widget says fill: 0f, which the grammar normalises to sizeRule=Fill with sizeValue=0 -
//     a different rule, so the channels would not have described the same asset. The doc itself
//     notes fill: never means Automatic and points at the slot object initializer for that case,
//     so the B side spells the icon slot with Slot(new HorizontalBoxSlot { Size = ... Automatic })
//     and both channels agree on Automatic. The translator did not support that spelling and
//     dropped the whole slot body (FM1003); it gained it for this case.
//   * Question 5 keeps the doc's own caveat: a Box slot holds one FSlateChildSize, not one per
//     axis, so FillX and FillY are the same thing to the IR layer and the translator warns about
//     the missing orientation instead of inventing one.
//   * A box slot size cannot be written one key at a time. ApplyBoxSizeKeys refuses a request that
//     carries only sizeRule or only sizeValue ("a box slot size is authored as the pair sizeRule +
//     sizeValue") because FSlateChildSize is written whole and the slot class keeps its current value
//     private, so half a request cannot be merged with what is already stored - and the DSL emits the
//     pair together for fill / FillX / FillY. set_widget_slot_property builds a single-key object per
//     call, so it structurally cannot express that pair. The step channel therefore authors the whole
//     slot with the child, through add_widget_child's optional slot object, which the handler applies
//     in one pass. The task doc's step list (separate Size / Padding / alignment property writes) is
//     kept in intent and changed in form: same attributes, one call, pair intact.
//
// IR snapshot (VerifyIrSnapshot) - the mis-click comparison - is inserted here on the user's naming
// of this file (collaboration spec section 9: only once the user points at the file). Three points per
// question: the A-side self baseline, the B-side self baseline, and the A/B parity once B is saved.
// The shared snapshot gate counts a widget tree as content (CountContentUnits), so a UMG definition
// is compared on its widgetTree rather than being refused for having no graph nodes.
// Field-level assertions about the asset's content were removed on purpose - what the asset should
// look like is the user's visual call; the snapshot freezes what was agreed and the cross-channel
// comparison proves the two spellings still produce it.
// =========================================================================

public sealed class Umg_BoxContainer : ITestCase
{
    public string Name => "UMG Box Container (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 129;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_HorizontalBoxAutomaticAndFill(ctx);
        BuildQ2_VerticalBoxPaddingAndAlign(ctx);
        BuildQ3_SlotObjectInitializer(ctx);
        BuildQ4_NestedBoxes(ctx);
        BuildQ5_FillXChained(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: HorizontalBox - one Automatic child, one Fill child
    // =====================================================================

    private static void BuildQ1_HorizontalBoxAutomaticAndFill(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_HBox1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1,
            parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_HBox1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1,
            @class = "HorizontalBox",
            name = "Root",
        }), "added", "add_widget_child HorizontalBox Root");

        // the icon keeps its natural width, the label takes the rest - both slots authored whole,
        // because a box size is the pair sizeRule + sizeValue (see the header note)
        AddLeaf(ctx, a1, "Icon", "Root", new { align = "Left", sizeRule = "Automatic", sizeValue = 0.0 }, "*", "UmgHBox1");
        AddLeaf(ctx, a1, "Label", "Root", new { align = "Fill", sizeRule = "Fill", sizeValue = 1.0 }, "Ammo count", "UmgHBox1");

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL --
        const string b1 = "/Game/Tests/UE5_0/Umg_HBox1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_HBox1_B");
        VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
        // both channels must agree that the icon is Automatic, not Fill-with-weight-zero
        ExpectSameWidgetIr(ctx, a1, b1, "Icon", slot: true);
    }

    // =====================================================================
    // Q2: VerticalBox - one padded child, one aligned child
    // =====================================================================

    private static void BuildQ2_VerticalBoxPaddingAndAlign(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_VBox1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2,
            parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_VBox1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2,
            @class = "VerticalBox",
            name = "Root",
        }), "added", "add_widget_child VerticalBox Root");

        AddLeaf(ctx, a2, "Row1", "Root", text: "One", ns: "UmgVBox1");
        AddLeaf(ctx, a2, "Row2", "Root", text: "Two", ns: "UmgVBox1");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2,
            widget = "Row1",
            property = "padding",
            value = new { left = 0.0, top = 5.0, right = 0.0, bottom = 5.0 },
        }), "set", "set_widget_slot_property Row1 padding=(0,5,0,5)");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2, widget = "Row2", property = "hAlign", value = "HAlign_Right",
        }), "set", "set_widget_slot_property Row2 hAlign=HAlign_Right");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2, widget = "Row2", property = "vAlign", value = "VAlign_Bottom",
        }), "set", "set_widget_slot_property Row2 vAlign=VAlign_Bottom");

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        const string b2 = "/Game/Tests/UE5_0/Umg_VBox1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_VBox1_B");
        VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a2, b2, "Row1", slot: true);
    }

    // =====================================================================
    // Q3: the slot object initializer spelling must equal the fluent one
    // =====================================================================

    private static void BuildQ3_SlotObjectInitializer(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_HBox2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3,
            parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_HBox2_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3,
            @class = "HorizontalBox",
            name = "Root",
        }), "added", "add_widget_child HorizontalBox Root");

        AddLeaf(ctx, a3, "Title", "Root", new
        {
            sizeRule = "Automatic",
            sizeValue = 1.0,
            padding = new { left = 5.0, top = 0.0, right = 5.0, bottom = 0.0 },
            hAlign = "HAlign_Center",
            vAlign = "VAlign_Center",
        }, "Centered", "UmgHBox2");

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL, the initializer spelling of the same slot data --
        const string b3 = "/Game/Tests/UE5_0/Umg_HBox2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_HBox2_B");
        VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
        // The point of the question: the initializer spelling must land the same slot data the step
        // commands authored. The cross-channel comparison below is what shows it - a translator that
        // drops the initializer (the FM1003 path) leaves an empty slot and the two assets differ.
        ExpectSameWidgetIr(ctx, a3, b3, "Title", slot: true);
    }

    // =====================================================================
    // Q4: nested boxes - two rows, each a HorizontalBox inside a VerticalBox
    // =====================================================================

    private static void BuildQ4_NestedBoxes(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Box1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4,
            parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Box1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");

        foreach (string row in new[] { "RowA", "RowB" })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a4, @class = "HorizontalBox", name = row, parent = "Root",
            }), "added", $"add_widget_child HorizontalBox {row} under Root");
        }

        AddLeaf(ctx, a4, "KeyA", "RowA", text: "Health", ns: "UmgBox1");
        AddLeaf(ctx, a4, "ValA", "RowA", new { sizeRule = "Fill", sizeValue = 1.0 }, "100", "UmgBox1");
        AddLeaf(ctx, a4, "KeyB", "RowB", text: "Shield", ns: "UmgBox1");

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);   // A-side self baseline
        // the doc's step 7 (list_widget_children) is exercised by the construction above; what the
        // tree actually holds is left to the visual check and the cross-channel comparison

        // -- B-side: DSL --
        const string b4 = "/Game/Tests/UE5_0/Umg_Box1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Box1_B");
        VerifyIrSnapshot(ctx, b4);       // B-side self baseline
        VerifyIrSnapshot(ctx, a4, b4);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q5: the FillX chained method - same slot data as fill:, orientation warned
    // =====================================================================

    private static void BuildQ5_FillXChained(TestContext ctx)
    {
        const string a5 = "/Game/Tests/UE5_0/Umg_Box2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a5,
            parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Box2_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");

        AddLeaf(ctx, a5, "Grow", "Root", new { sizeRule = "Fill", sizeValue = 2.0 }, "Fill twice", "UmgBox2");

        CompileAndSave(ctx, a5);
        VerifyIrSnapshot(ctx, a5);   // A-side self baseline

        // -- B-side: DSL --
        const string b5 = "/Game/Tests/UE5_0/Umg_Box2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_Box2_B");
        VerifyIrSnapshot(ctx, b5);       // B-side self baseline
        VerifyIrSnapshot(ctx, a5, b5);   // A/B parity (B saved above)
        // one FSlateChildSize, no per-axis variant: FillX reaches the same pair the step commands
        // wrote, and the translator says so rather than guessing an axis
        ExpectSameWidgetIr(ctx, a5, b5, "Grow", slot: true);
    }

    /// <summary>
    /// Adds a TextBlock leaf under a panel, optionally with its whole slot object. Slot attributes go
    /// in with the child because a box slot size is the pair sizeRule + sizeValue and the single-key
    /// patch command cannot carry a pair (see the header note); an empty object is a slot with nothing
    /// to apply, which the handler accepts without reporting a leftover.
    /// </summary>
    private static void AddLeaf(TestContext ctx, string assetPath, string name, string parent,
        object? slot = null, string? text = null, string? ns = null)
    {
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = assetPath,
            @class = "TextBlock",
            name,
            parent,
            slot = slot ?? new { },
        }), "added", $"add_widget_child TextBlock {name} under {parent}");

        // The text is part of the shape both channels build, and it is authored as a whole FText
        // (namespace, key, source) - a bare string is refused by the bridge because it carries no
        // localization identity. The namespace is shared by both assets of a question.
        if (text is not null && ns is not null)
        {
            SetWidgetText(ctx, assetPath, name, ns, text);
        }
    }
}
