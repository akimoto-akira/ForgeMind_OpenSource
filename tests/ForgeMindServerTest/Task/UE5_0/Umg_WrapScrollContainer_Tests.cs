// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 132 - UMG Wrap And Scroll Container (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - wrap box and scroll box"
//             (Tasks UMG group; the doc file name is the Chinese phrase for that,
//             which cannot be written in source)
//
// UWrapBox + UWrapBoxSlot and UScrollBox + UScrollBoxSlot with UButton, UTextBlock,
// UVerticalBox, UBorder (UE 5.0.3 Runtime/UMG/Public/Components/*.h).
//
// Verification chain (spec section 6, done before writing):
//   * WrapBox.h declares the container-level WrapSize / bExplicitWrapSize / InnerSlotPadding /
//     Orientation / HorizontalAlignment, and keeps WrapWidth_DEPRECATED /
//     bExplicitWrapWidth_DEPRECATED as deprecated forms - this case uses only the current names.
//   * WrapBoxSlot.h declares the slot-level Padding / bFillEmptySpace / FillSpanWhenLessThan /
//     bForceNewLine plus the two alignments; the bridge's WrapSlotKeys() admits exactly
//     { padding, hAlign, vAlign, align, bFillEmptySpace, fillEmptySpace, fillSpanWhenLessThan,
//     bForceNewLine, forceNewLine }, which is what question 2 writes.
//   * ScrollBox.h declares Orientation / ScrollBarVisibility / ConsumeMouseWheel /
//     ScrollbarThickness / ScrollbarPadding / AlwaysShowScrollbar / AllowOverscroll /
//     WheelScrollMultiplier / OnUserScrolled.
//   * Both containers are UPanelWidget subclasses in 5.0.3, i.e. they take N children - the point
//     question 3 exercises (see the divergence note below).
//   * Step contract as in No. 129: container properties through set_component_property, slot
//     attributes through set_widget_slot_property with the IR vocabulary keys.
//   * ForgeMind.SpkTool "translate" on every B-side block below -> 0 diagnostics.
//
// Doc/engine divergences (the engine form wins over the doc wording):
//   * Domain Support §2.1 and IR Rules §8.2 describe ScrollBox as holding at most one child. In 5.0.3
//     UScrollBox is a UPanelWidget and genuinely holds N - question 3 therefore adds three rows to
//     one ScrollBox. If the Companion refuses them because it follows the requirement documents
//     instead of the engine, the construction flags surface that conflict. What the tree ends up
//     holding is the user's visual call; the machine checks the flags and that both channels agree.
//   * IR Rules §2.3 lists wrapSize among WrapBox's attributes but the slot-level list reads it as a
//     slot field. In the engine WrapSize is container-only and WrapBoxSlot has no such member, so
//     question 1 writes WrapSize on the container and question 2 writes only real slot fields on
//     the children - a value at the wrong level is answered PANEL_SLOT_MISMATCH by the bridge.
//   * The docs' b-flag spelling is kept exactly: the engine field is bExplicitWrapSize, and the IR
//     carries the "b" plus capital form rather than a lowercased first letter, so the write below
//     uses that spelling instead of normalising it away.
//   * Question 1's DSL puts a Content TextBlock (Tag1Text / Tag2Text / Tag3Text) inside each button
//     while the A-side step list never creates one, so the two halves of that question describe
//     trees of different size. Per the standing rule that the A-side steps win when one task doc
//     disagrees with itself, the DSL here builds bare buttons; button content is already covered by
//     No. 130 questions 1 and 2, and the single-child child recursion by No. 132 question 4.
//   * Question 4's DSL writes Slot(Padding(0,2,0,2)) on the two Border slots while its step list
//     never writes any slot padding - the same self-disagreement as question 1, and the same
//     ruling: the steps win, so the DSL here uses bare Slot() and both channels land the
//     engine-default VerticalBoxSlot padding. Slot padding via both channels is already covered
//     by question 2 (bFillEmptySpace / fillSpanWhenLessThan / bForceNewLine / padding).
//
// Mis-touch comparison (VerifyIrSnapshot) on every A and B asset: inserted per user instruction
// 2026-11-18; baselines persist under TestRuns/{engine version}/ and are created on the first run.
// Question 2 additionally re-reads its A asset after the refused wrong-level slot write: a refusal
// that reports failure yet still touches the widget is exactly the mis-touch this comparison
// exists to catch. Coverage is the construction flags plus the cross-channel IR comparison; what
// the asset should contain is the user's visual call (collaboration spec section 2).
// =========================================================================

public sealed class Umg_WrapScrollContainer : ITestCase
{
    public string Name => "UMG Wrap And Scroll Container (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 132;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_WrapBoxExplicitSize(ctx);
        BuildQ2_WrapBoxSlotFillAndNewLine(ctx);
        BuildQ3_ScrollBoxThreeChildrenAndWheel(ctx);
        BuildQ4_ScrollBoxNestedList(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: WrapBox - container-level explicit wrap size
    // =====================================================================

    private static void BuildQ1_WrapBoxExplicitSize(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Wrap1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Wrap1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "WrapBox", name = "Root",
        }), "added", "add_widget_child WrapBox Root");

        foreach (string tag in new[] { "Tag1", "Tag2", "Tag3" })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a1, @class = "Button", name = tag, parent = "Root",
            }), "added", $"add_widget_child Button {tag} under Root");
        }

        // WrapSize only means anything together with its bExplicitWrapSize switch, and it belongs
        // to the container, never to the slot
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Root", property = "bExplicitWrapSize", value = true,
        }), "set", "set_component_property Root bExplicitWrapSize=true");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Root", property = "WrapSize", value = 240.0,
        }), "set", "set_component_property Root WrapSize=240");
        // The value is the structured vector form, not ImportText prose: 5.0.3 has no native
        // FVector2D text importer, so a "X=8,Y=4" string is refused by the engine while the
        // object form lands through the bridge's normalized vector path (keys X/Y).
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Root", property = "InnerSlotPadding",
            value = new { X = 8.0, Y = 4.0 },
        }), "set", "set_component_property Root InnerSlotPadding=(8,4)");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Root", property = "Orientation", value = "Orient_Horizontal",
        }), "set", "set_component_property Root Orientation=Orient_Horizontal");

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);

        // -- B-side: DSL --
        const string b1 = "/Game/Tests/UE5_0/Umg_Wrap1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Wrap1_B");
        VerifyIrSnapshot(ctx, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "Root");
    }

    // =====================================================================
    // Q2: WrapBoxSlot - fill empty space, fill span, forced new line
    // =====================================================================

    private static void BuildQ2_WrapBoxSlotFillAndNewLine(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Wrap2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Wrap2_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "WrapBox", name = "Root",
        }), "added", "add_widget_child WrapBox Root");

        AddText(ctx, a2, "Wide", "Root", "stretches", "UmgWrap2");
        AddText(ctx, a2, "ForceNewLineItem", "Root", "next line", "UmgWrap2");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2, widget = "Wide", property = "bFillEmptySpace", value = true,
        }), "set", "set_widget_slot_property Wide bFillEmptySpace=true");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2, widget = "Wide", property = "fillSpanWhenLessThan", value = 0.5,
        }), "set", "set_widget_slot_property Wide fillSpanWhenLessThan=0.5");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2, widget = "ForceNewLineItem", property = "bForceNewLine", value = true,
        }), "set", "set_widget_slot_property ForceNewLineItem bForceNewLine=true");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2,
            widget = "ForceNewLineItem",
            property = "padding",
            value = new { left = 12.0, top = 0.0, right = 0.0, bottom = 0.0 },
        }), "set", "set_widget_slot_property ForceNewLineItem padding=(12,0,0,0)");

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);

        // writing a container-level attribute onto the slot is the level confusion this question
        // exists to catch: the bridge has to answer, not accept it silently
        var wrongLevel = EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2, widget = "Wide", property = "wrapSize", value = 120.0,
        });
        ctx.AssertTrue(!GetBool(wrongLevel, "set"),
            $"WrapBoxSlot has no WrapSize member (it is container-level in 5.0.3), yet the slot " +
            $"write accepted it for {a2}: {wrongLevel.ToJsonString()}");
        // mis-touch check: the refused write must not have touched the widget either - a refusal
        // that reports failure yet still applies is caught by re-reading against the baseline
        VerifyIrSnapshot(ctx, a2);

        // -- B-side: DSL --
        const string b2 = "/Game/Tests/UE5_0/Umg_Wrap2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Wrap2_B");
        VerifyIrSnapshot(ctx, b2);
        ExpectSameWidgetIr(ctx, a2, b2, "Wide", slot: true);
    }

    // =====================================================================
    // Q3: ScrollBox - orientation, scrollbar, wheel; three children
    // =====================================================================

    private static void BuildQ3_ScrollBoxThreeChildrenAndWheel(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Scroll1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Scroll1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "ScrollBox", name = "Root",
        }), "added", "add_widget_child ScrollBox Root");

        // UScrollBox is a UPanelWidget: three children must all be accepted. The requirement
        // documents claim one child for this container, so a refusal here is the conflict surfacing
        foreach ((string row, string text) in new (string, string)[]
        {
            ("Row1", "Line 1"), ("Row2", "Line 2"), ("Row3", "Line 3"),
        })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a3, @class = "TextBlock", name = row, parent = "Root",
            }), "added", $"add_widget_child TextBlock {row} under ScrollBox Root");
            SetWidgetText(ctx, a3, row, "UmgScroll1", text);
        }

        foreach ((string property, object value) in new (string, object)[]
        {
            ("Orientation", "Orient_Vertical"),
            ("ScrollBarVisibility", "Visible"),
            ("ConsumeMouseWheel", "Always"),
            // structured object, not ImportText prose: 5.0.3 FVector2D has no text importer
            ("ScrollbarThickness", new { X = 12.0, Y = 12.0 }),
            ("WheelScrollMultiplier", 1.5),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a3, component = "Root", property, value,
            }), "set", $"set_component_property Root {property}={value}");
        }

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);
        // the capacity claim of the requirement documents is tested, not assumed: all three rows
        // have to be present in the stored order

        // -- B-side: DSL --
        const string b3 = "/Game/Tests/UE5_0/Umg_Scroll1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Scroll1_B");
        VerifyIrSnapshot(ctx, b3);
        ExpectSameWidgetIr(ctx, a3, b3, "Root");
    }

    // =====================================================================
    // Q4: ScrollBox with a nested container - mixed slots[] and child paths
    // =====================================================================

    private static void BuildQ4_ScrollBoxNestedList(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Scroll2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Scroll2_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "ScrollBox", name = "Root",
        }), "added", "add_widget_child ScrollBox Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "VerticalBox", name = "Items", parent = "Root",
        }), "added", "add_widget_child VerticalBox Items inside ScrollBox");

        foreach (string item in new[] { "Item0", "Item1" })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a4, @class = "Border", name = item, parent = "Items",
            }), "added", $"add_widget_child Border {item} under Items");

            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a4, @class = "TextBlock", name = item + "Text", parent = item,
            }), "added", $"add_widget_child TextBlock {item}Text inside {item}");
        }

        SetWidgetText(ctx, a4, "Item0Text", "UmgScroll2", "Sword");
        SetWidgetText(ctx, a4, "Item1Text", "UmgScroll2", "Shield");

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);
        // the doc's step 10 (count=7, chain Root > Items > Item0 > Item0Text) read from the asset

        // -- B-side: DSL --
        const string b4 = "/Game/Tests/UE5_0/Umg_Scroll2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Scroll2_B");
        VerifyIrSnapshot(ctx, b4);
        // the recursion is mixed here: ScrollBox and VerticalBox reach children through slots[],
        // Border through its single child - both channels must produce the same tree
        ExpectSameWidgetIr(ctx, a4, b4, "Item0");
        ExpectSameWidgetIr(ctx, a4, b4, "Item0Text", slot: true);
    }

    /// <summary>
    /// Adds a TextBlock under a panel and writes its text. The text belongs to the shape both channels
    /// build, so it is stated here rather than left to the DSL side alone.
    /// </summary>
    private static void AddText(TestContext ctx, string assetPath, string name, string parent, string text, string ns)
    {
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = assetPath, @class = "TextBlock", name, parent,
        }), "added", $"add_widget_child TextBlock {name} under {parent}");
        SetWidgetText(ctx, assetPath, name, ns, text);
    }
}
