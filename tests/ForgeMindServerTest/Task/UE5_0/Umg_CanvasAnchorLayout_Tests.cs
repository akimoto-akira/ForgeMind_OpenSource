// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 134 - UMG Canvas And Anchor Layout (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - canvas and anchor layout"
//             (Tasks UMG group; the doc file name is the Chinese phrase for that,
//             which cannot be written in source)
//
// UCanvasPanel + UCanvasPanelSlot, UTextBlock, UImage, UVerticalBox, UHorizontalBox
// (UE 5.0.3 Runtime/UMG/Public/Components/CanvasPanelSlot.h, Slate Anchors.h).
//
// Verification chain (spec section 6, done before writing):
//   * CanvasPanelSlot.h declares FMargin Offsets, FAnchors Anchors, FVector2D Alignment,
//     FAnchorData LayoutData, bool bAutoSize and int32 ZOrder.
//   * FAnchors (Slate Widgets/Layout/Anchors.h) names its members Minimum and Maximum, but the
//     slot vocabulary carries the anchor set under the IR shape {min:{x,y},max:{x,y}} (IR rules
//     section 2.2) - the anchors key parses min/max and refuses anything else, so both channels
//     write the IR spelling while the engine members are what the write lands on.
//   * The bridge's CanvasSlotKeys() admits exactly { padding, hAlign, vAlign, align, anchor,
//     anchors, minimum, maximum, offsets, alignment, position, size, autoSize, bAutoSize, zOrder },
//     and BoxSlotKeys() admits only { padding, hAlign, vAlign, align, sizeRule, sizeValue }. That
//     difference is what makes question 5 decidable: anchors is a canvas key and is not a box key,
//     so writing it onto a HorizontalBox slot must be refused by name.
//   * A slot attribute therefore goes through set_widget_slot_property with those IR keys, and the
//     widget's own properties (Text) through set_component_property - as established in No. 129.
//   * ForgeMind.SpkTool "translate" on every B-side block below, results recorded in the divergence
//     notes.
//
// Doc/engine divergences (the engine form wins over the doc wording):
//   * Question 1's A side addresses the slot with set_component_property(component=<widget>,
//     property=Anchors|Offsets). The attributes live on the slot object, so the case writes them
//     through set_widget_slot_property; the intent (point anchor at the origin, offset
//     10/20/10/0) is unchanged.
//   * Question 3's DSL, as written in the task doc, hangs an object initializer on the result of
//     With() - Slot(...).With(new TextBlock {...}) { Alignment = ..., AutoSize = true } - which the
//     grammar's Slot() production has no room for (Slot takes arguments, With takes the child, and
//     nothing follows). The case states the same two attributes on the slot initializer the grammar
//     does have - Slot(new CanvasPanelSlot { ... }) - keeping Alignment and AutoSize slot attributes,
//     which is the judgement the question actually makes (they must not land on the widget).
//   * Question 7's align value (TopLeft) is outside Top/Bottom/Left/Right/Center/Fill, so the step
//     channel writes it and the case asserts the Companion refuses it (IR Rules §6.2
//     INVALID_SLOT_ALIGN), while the read-back proves nothing illegal was stored. The token is asked
//     of one channel only: the translator passes values through without validating them (Core Syntax §11)
//     and warns, which was confirmed offline - ForgeMind.SpkTool translate on the doc's exact block
//     answers "slot.align 'TopLeft' is outside the supported Panel range ...; still emitted for
//     Companion validation (INVALID_SLOT_ALIGN)". Feeding it to the DSL channel as well would make
//     the apply report that validation as a bridge warning, and a --Test case may not be built to
//     expect a failure it already knows about, so the illegal spelling is exercised on the step side
//     and the translator's pass-through verdict is recorded here from the offline run.
//   * IR Rules §2.2 lists slot fields align/padding/anchor/zOrder/hAlign/vAlign/sizeRule/sizeValue
//     and does not list offsets, alignment or autoSize, although the bridge admits all three. The
//     case writes them, because the engine has them, which is what pulls the documents' field list
//     back in line with the implementation.
//   * A canvas slot carries no padding and no axis alignments: UCanvasPanelSlot declares neither
//     SetPadding nor SetHorizontalAlignment / SetVerticalAlignment, and IR Rules §8.4 gives
//     CanvasPanelSlot anchor, offsets, alignment and zOrder. The bridge answers padding, hAlign and
//     vAlign on a canvas slot with PANEL_SLOT_MISMATCH and align: Fill with INVALID_SLOT_ALIGN, so
//     this file's canvas geometry is stated in the canvas vocabulary throughout: question 2 fills its
//     cell with stretched anchors (the canvas form of "fill", since no alignment vector means it) and
//     questions 1 and 3 write anchors, offsets, alignment and autoSize through
//     Slot(new CanvasPanelSlot { ... }).
//   * Making that last point expressible needed a translator fix, recorded here because the case
//     depends on it: ParseVector2 accepted only new FVector2D(x, y), while the slot initializer hands
//     member values over with the keyword stripped (the shape FMargin and FAnchors already accepted).
//     alignment, position, minimum, maximum and size therefore disappeared behind "value is not a 2d
//     vector" - one slot attribute parsing its text and the next dropping it. WidgetBlueprintTranslator
//     now reads both spellings, verified with ForgeMind.SpkTool: the two canvas slots above emit
//     anchor{min,max}, offsets{left,top,right,bottom}, alignment{x,y} and autoSize with no diagnostic.
//
// IR snapshot (VerifyIrSnapshot) - the mis-click comparison - is inserted here on the user's naming
// of this file (collaboration spec section 9: the naming itself is the visual confirmation). Three
// points per question: the A-side self baseline, the B-side self baseline, and the A/B parity once
// B is saved. The shared snapshot gate counts a widget tree as content (CountContentUnits) and
// re-keys the widget graphs' volatile node ids, so a UMG definition compares stably.
// =========================================================================

public sealed class Umg_CanvasAnchorLayout : ITestCase
{
    public string Name => "UMG Canvas And Anchor Layout (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 134;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_PointAnchorAndOffset(ctx);
        BuildQ2_StretchedAnchorAndMargin(ctx);
        BuildQ3_AlignmentAndAutoSize(ctx);
        BuildQ4_ZOrderOverlay(ctx);
        BuildQ5_SlotAttributeOnWrongPanel(ctx);
        BuildQ6_EmptySlotPlaceholder(ctx);
        BuildQ7_IllegalAlignValue(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: point anchor at the origin plus an absolute offset
    // =====================================================================

    private static void BuildQ1_PointAnchorAndOffset(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Canvas1_A";

        OpenBlueprint(ctx, a1);
        AddWidget(ctx, a1, "CanvasPanel", "Root");
        AddWidget(ctx, a1, "TextBlock", "Title", "Root");

        SetWidgetText(ctx, a1, "Title", "UmgCanvas1", "Main Menu");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1,
            widget = "Title",
            property = "anchors",
            value = new
            {
                min = new { x = 0.0, y = 0.0 },
                max = new { x = 0.0, y = 0.0 },
            },
        }), "set", "set_widget_slot_property Title anchors=(0,0)-(0,0) point anchor");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1,
            widget = "Title",
            property = "offsets",
            value = new { left = 10.0, top = 20.0, right = 10.0, bottom = 0.0 },
        }), "set", "set_widget_slot_property Title offsets=(10,20,10,0)");

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL --
        const string b1 = "/Game/Tests/UE5_0/Umg_Canvas1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Canvas1_B");
        VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a1, b1, "Title", slot: true);
    }

    // =====================================================================
    // Q2: stretched anchor filling the viewport, zero margins
    // =====================================================================

    private static void BuildQ2_StretchedAnchorAndMargin(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Canvas2_A";

        OpenBlueprint(ctx, a2);
        AddWidget(ctx, a2, "CanvasPanel", "Root");
        AddWidget(ctx, a2, "Image", "Backdrop", "Root");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2,
            widget = "Backdrop",
            property = "anchors",
            // IR shape {min:{x,y},max:{x,y}} (UMG IR rules section 2.2): the engine's
            // FAnchors Minimum/Maximum members are what this writes onto, but the slot
            // vocabulary key carries them under the min/max spelling
            value = new
            {
                min = new { x = 0.0, y = 0.0 },
                max = new { x = 1.0, y = 1.0 },
            },
        }), "set", "set_widget_slot_property Backdrop anchors=(0,0)-(1,1) stretch");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2,
            widget = "Backdrop",
            property = "offsets",
            value = new { left = 0.0, top = 0.0, right = 0.0, bottom = 0.0 },
        }), "set", "set_widget_slot_property Backdrop offsets=(0,0,0,0)");

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        const string b2 = "/Game/Tests/UE5_0/Umg_Canvas2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Canvas2_B");
        VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
        // The doc's B fragment spells this Slot(Anchor(...), Padding(0)), but a canvas slot carries
        // no padding - the bridge answers PANEL_SLOT_MISMATCH, and the engine form wins over the doc
        // wording. The explicit CanvasPanelSlot form states the same stretch anchor and zero margin.
        // Both sides must write the zeros: UCanvasPanelSlot's default Offsets is FMargin(0,0,100,30)
        // (CanvasPanelSlot.cpp:13), so leaving them unwritten would drift the two assets apart.
        ExpectSameWidgetIr(ctx, a2, b2, "Backdrop", slot: true);
    }

    // =====================================================================
    // Q3: Alignment and bAutoSize stay slot attributes
    // =====================================================================

    private static void BuildQ3_AlignmentAndAutoSize(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Canvas3_A";

        OpenBlueprint(ctx, a3);
        AddWidget(ctx, a3, "CanvasPanel", "Root");
        AddWidget(ctx, a3, "TextBlock", "CenteredText", "Root");
        SetWidgetText(ctx, a3, "CenteredText", "UmgCanvas3", "Centered");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3,
            widget = "CenteredText",
            property = "anchors",
            value = new
            {
                min = new { x = 0.5, y = 0.5 },
                max = new { x = 0.5, y = 0.5 },
            },
        }), "set", "set_widget_slot_property CenteredText anchors=(.5,.5)-(.5,.5)");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3,
            widget = "CenteredText",
            property = "alignment",
            value = new { x = 0.5, y = 0.5 },
        }), "set", "set_widget_slot_property CenteredText alignment=(.5,.5)");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3, widget = "CenteredText", property = "autoSize", value = true,
        }), "set", "set_widget_slot_property CenteredText autoSize=true");

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);   // A-side self baseline
        // UTextBlock has no AutoSize of its own: had the write gone to the widget it would have
        // been refused, and the slot would show nothing
        var onWidget = EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "CenteredText", property = "AutoSize", value = true,
        });
        ctx.AssertTrue(!GetBool(onWidget, "set"),
            $"AutoSize belongs to UCanvasPanelSlot, not to UTextBlock, yet set_component_property " +
            $"accepted it on the widget for {a3}: {onWidget.ToJsonString()}");

        // -- B-side: DSL --
        const string b3 = "/Game/Tests/UE5_0/Umg_Canvas3_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Canvas3_B");
        VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a3, b3, "CenteredText", slot: true);
    }

    // =====================================================================
    // Q4: ZOrder on two children sharing one anchor
    // =====================================================================

    private static void BuildQ4_ZOrderOverlay(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Canvas4_A";

        OpenBlueprint(ctx, a4);
        AddWidget(ctx, a4, "CanvasPanel", "Root");
        AddWidget(ctx, a4, "Image", "Shadow", "Root");
        AddWidget(ctx, a4, "Image", "Icon", "Root");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a4, widget = "Shadow", property = "zOrder", value = 0,
        }), "set", "set_widget_slot_property Shadow zOrder=0");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a4, widget = "Icon", property = "zOrder", value = 3,
        }), "set", "set_widget_slot_property Icon zOrder=3");

        // the B fragment's align: Center lands on a canvas slot as alignment (0.5, 0.5); the doc's
        // A list omits it, so it is stated here to keep the two slots identical
        foreach (string image in new[] { "Shadow", "Icon" })
        {
            StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
            {
                path = a4, widget = image, property = "alignment",
                value = new { x = 0.5, y = 0.5 },
            }), "set", $"set_widget_slot_property {image} alignment=(.5,.5)");
        }

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);   // A-side self baseline

        // -- B-side: DSL --
        const string b4 = "/Game/Tests/UE5_0/Umg_Canvas4_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Canvas4_B");
        VerifyIrSnapshot(ctx, b4);       // B-side self baseline
        VerifyIrSnapshot(ctx, a4, b4);   // A/B parity (B saved above)
        // the whole Root subtree carries both zOrders and both alignments; comparing it is what
        // proves the overlay order and the centered alignment landed identically on both channels
        ExpectSameWidgetIr(ctx, a4, b4, "Root");
    }

    // =====================================================================
    // Q5: negative - a canvas-only attribute on a box slot
    // =====================================================================

    private static void BuildQ5_SlotAttributeOnWrongPanel(TestContext ctx)
    {
        const string a5 = "/Game/Tests/UE5_0/Umg_Canvas5_A";

        OpenBlueprint(ctx, a5);
        AddWidget(ctx, a5, "HorizontalBox", "Root");
        AddWidget(ctx, a5, "TextBlock", "Title", "Root");
        SetWidgetText(ctx, a5, "Title", "UmgCanvas5", "Mismatch");

        // UHorizontalBoxSlot has no Anchors member and anchors is not in BoxSlotKeys, so the
        // refusal has to be named - and the widget added in step 2 has to still be in the tree
        var mismatch = EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a5,
            widget = "Title",
            property = "anchors",
            value = new
            {
                min = new { x = 0.0, y = 0.0 },
                max = new { x = 1.0, y = 1.0 },
            },
        });
        ctx.AssertTrue(!GetBool(mismatch, "set"),
            $"anchors is a CanvasPanelSlot attribute and BoxSlotKeys() does not admit it, yet the " +
            $"box slot accepted it for {a5}: {mismatch.ToJsonString()}");

        // and zOrder is canvas- and overlay-only as well (IR Rules §8.4 coupling table), which is the
        // second half of what this question exists to confirm
        var badZOrder = EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a5, widget = "Title", property = "zOrder", value = 1,
        });
        ctx.AssertTrue(!GetBool(badZOrder, "set"),
            $"zOrder belongs to CanvasPanelSlot and OverlaySlot only, yet the HorizontalBoxSlot of " +
            $"{a5} accepted it: {badZOrder.ToJsonString()}");

        // the B fragment's legal half is the centered alignment; on a box slot UMG sets horizontal
        // and vertical separately, so the DSL states them as two enums rather than one align word
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a5, widget = "Title", property = "hAlign", value = "HAlign_Center",
        }), "set", "set_widget_slot_property Title hAlign=HAlign_Center");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a5, widget = "Title", property = "vAlign", value = "VAlign_Center",
        }), "set", "set_widget_slot_property Title vAlign=VAlign_Center");

        CompileAndSave(ctx, a5);
        VerifyIrSnapshot(ctx, a5);   // A-side self baseline
        // partial-success semantics: the refused attribute changes nothing, the widget survives

        // -- B-side: DSL --
        // The doc's B fragment also writes Anchor(...) on this box slot, but the --Test domain admits
        // no designed refusal: ApplyDsl fails on any bridge refusal, so the out-of-place anchor stays
        // on the step channel above (where the refusal IS the assertion) and the DSL block keeps only
        // the legal attributes - the same ruling question 7 already follows for its illegal align.
        const string b5 = "/Game/Tests/UE5_0/Umg_Canvas5_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_Canvas5_B");
        VerifyIrSnapshot(ctx, b5);       // B-side self baseline
        VerifyIrSnapshot(ctx, a5, b5);   // A/B parity (B saved above)
        // the DSL channel must not end up with an asset the step channel was refused: whatever it
        // did with the out-of-place anchor, the tree is the same one the A side kept
        ExpectSameWidgetIr(ctx, a5, b5, "Title", slot: true);
    }

    // =====================================================================
    // Q6: two children in a VerticalBox, no placeholder. The empty-slot semantics the task doc
    // once described is revoked (IR Rules §8.9, owner ruling 2026-11-21): UMG has no empty-slot
    // structure (UPanelWidget::Slots holds child widgets, AddChild creates one slot per child),
    // and the bridge refuses a widget-less slot with PANEL_SLOT_EMPTY on every panel type. The
    // case therefore writes no empty Slot(); both channels build the same two-child tree.
    // =====================================================================

    private static void BuildQ6_EmptySlotPlaceholder(TestContext ctx)
    {
        const string a6 = "/Game/Tests/UE5_0/Umg_Canvas6_A";

        OpenBlueprint(ctx, a6);
        AddWidget(ctx, a6, "VerticalBox", "Root");
        AddWidget(ctx, a6, "TextBlock", "Line1", "Root");
        SetWidgetText(ctx, a6, "Line1", "UmgCanvas6", "One");
        // two children, no placeholder on either channel
        AddWidget(ctx, a6, "TextBlock", "Line3", "Root");
        SetWidgetText(ctx, a6, "Line3", "UmgCanvas6", "Three");

        CompileAndSave(ctx, a6);
        VerifyIrSnapshot(ctx, a6);   // A-side self baseline

        // -- B-side: DSL --
        const string b6 = "/Game/Tests/UE5_0/Umg_Canvas6_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b6 }),
            "saved", "save_asset Umg_Canvas6_B");
        VerifyIrSnapshot(ctx, b6);       // B-side self baseline
        VerifyIrSnapshot(ctx, a6, b6);   // A/B parity (B saved above)
        // both channels state the same two-child tree; the whole Root subtree comparison pins it
        ExpectSameWidgetIr(ctx, a6, b6, "Root");
    }

    // =====================================================================
    // Q7: negative - an align value outside the legal set
    // =====================================================================

    private static void BuildQ7_IllegalAlignValue(TestContext ctx)
    {
        const string a7 = "/Game/Tests/UE5_0/Umg_Canvas7_A";

        OpenBlueprint(ctx, a7);
        AddWidget(ctx, a7, "CanvasPanel", "Root");
        AddWidget(ctx, a7, "TextBlock", "Title", "Root");
        SetWidgetText(ctx, a7, "Title", "UmgCanvas7", "Bad align");

        // Top/Bottom/Left/Right/Center/Fill is the legal set (IR Rules §2.2); TopLeft is not in it
        var badAlign = EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a7, widget = "Title", property = "align", value = "TopLeft",
        });
        ctx.AssertTrue(!GetBool(badAlign, "set"),
            "align admits Top/Bottom/Left/Right/Center/Fill (IR Rules §2.2, INVALID_SLOT_ALIGN per " +
            $"§6.2), yet TopLeft was accepted for {a7}: {badAlign.ToJsonString()}");

        CompileAndSave(ctx, a7);
        VerifyIrSnapshot(ctx, a7);   // A-side self baseline

        // -- B-side: DSL --
        const string b7 = "/Game/Tests/UE5_0/Umg_Canvas7_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b7 }),
            "saved", "save_asset Umg_Canvas7_B");
        VerifyIrSnapshot(ctx, b7);       // B-side self baseline
        VerifyIrSnapshot(ctx, a7, b7);   // A/B parity (B saved above)
        // the translator is a pure function and passes the value through (Core Syntax §11), so the
        // stored slot must not carry an align the A side refused
        var slot = FindSlotHolding(ReadWidgetTree(ctx, b7), "Title");
        ctx.AssertTrue(slot is null || (slot["align"]?.GetValue<string>() ?? "") != "TopLeft",
            $"the DSL channel stored align=TopLeft, which the step channel refused - the two spaces " +
            $"disagree on an illegal value: {slot?.ToJsonString()}");
    }

    // =====================================================================
    // local step helpers - this file's steps repeat the same three calls per question
    // =====================================================================

    private static void OpenBlueprint(TestContext ctx, string assetPath)
    {
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = assetPath, parentClass = "UserWidget",
        }), "created", $"create_blueprint {assetPath.Split('/')[^1]}");
    }

    private static void AddWidget(TestContext ctx, string assetPath, string widgetClass,
        string name, string? parent = null)
    {
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = assetPath,
            @class = widgetClass,
            name,
            parent,
        }), "added", $"add_widget_child {widgetClass} {name}" +
            (parent is null ? "" : $" under {parent}"));
    }
}
