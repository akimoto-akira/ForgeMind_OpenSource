// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 136 - UMG WidgetSwitcher NamedSlot Cross-Blueprint Reference (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - switcher, named slot and
//             cross blueprint reference" (Tasks UMG group; the doc file name is
//             the Chinese phrase for that, which cannot be written in source)
//
// UWidgetSwitcher + UWidgetSwitcherSlot, UNamedSlot, and a widget tree node that
// references another widget blueprint (UE 5.0.3 Runtime/UMG/Public/Components/*.h).
//
// Verification chain (spec section 6, done before writing):
//   * WidgetSwitcher.h carries the container-level int32 ActiveWidgetIndex; WidgetSwitcherSlot.h
//     carries Padding and the two alignments, so SwitchSlotKeys share the generic box vocabulary.
//   * NamedSlot.h declares no reflected slot-name property on UNamedSlot, so the slot's identity is
//     carried by the widget's own Name. INamedSlotInterface::GetSlotNames and SetContentForSlot are
//     plain C++ virtuals with no UFUNCTION marker, therefore unreachable from a blueprint graph -
//     question 3 stays in the widget-tree layer, as the doc requires.
//   * The A-side step verb add_widget_child refuses a duplicate widget name (its own comment cites
//     UMG IR rules §8.1 for tree-wide uniqueness). A refusal like that must not be authored into a
//     question: see the removed question 5 note below.
//   * IR envelope for question 4's A side was read from the translator itself, not written by hand:
//     SpkTool translate on the reference shape prints
//       {"version":"5.0","batch":true,"assets":[{"version":"5.0","assetType":"widget_blueprint",
//        "path":...,"mode":"create","compile":true,"save":false,
//        "definition":{"widgetTree":[...],"graphs":[]}}]}
//     and the reference node as {"type":"WidgetBlueprintReference","name":"SubPanel","assetPath":...},
//     with the root panel automatically named Root. The A side sends that same envelope through
//     apply_asset_ir so both channels author one shape.
//   * ForgeMind.SpkTool "translate" on every B-side block below, results recorded in the notes.
//
// Doc/engine divergences (the engine form wins over the doc wording):
//   * The doc builds question 4's A side through the batch Asset IR channel rather than step commands,
//     because WidgetBlueprintReference is an IR marker and not an engine class name. The bridge has
//     since (2026-11-21) learned to resolve that shape - add_widget_child accepts the referenced widget
//     blueprint's asset path and instantiates its generated class - so the step channel could express
//     it too; the case keeps the doc's channel choice. What it no longer does is create the asset twice:
//     an earlier version called create_blueprint and then sent mode=create at the same path, and a
//     duplicate create is refused with ASSET_ALREADY_EXISTS now that "already exists" sees assets the
//     session has created but not saved (see ForgeMindBlueprintUtils::AssetAlreadyExists).
//   * Question 1's DSL puts Padding on page 0 and alignments on page 1 that the A-side steps do not
//     write. Since the question's premise is one shape built two ways, the A side gains the same two
//     slot writes rather than the DSL losing them.
//   * Question 5 (deep tree + duplicate widget name) was removed on 2026-11-21 by the user's ruling:
//     it was authored around a refusal - a second 'Leaf' - which the shared DSL check in
//     BlueprintTestHelper treats as a distribution failure, because a case may not pre-assume one.
//     Two framework measurements taken while it was written are worth keeping here: the Asset IR
//     read-back goes through System.Text.Json with a default ceiling of 64 nesting levels and one
//     widget level costs three of them, and probing the translator with ForgeMind.SpkTool showed a
//     chain of 21 levels emitting with diagnostics (0) while 22 fails with FM1007
//     "Block emitted unparseable IR JSON ... maximum configured depth of 64 has been exceeded" on a
//     perfectly well-formed document. IR Rules §8.8 recommends a tree no deeper than 32, which the
//     current reader cannot express at all. Raising the reader depth, or restating §8.8 in JSON terms,
//     is the framework decision that would let a depth question exist; until then none is written.
//
//   * Both channels of question 4 originally opened the reference node with align "Fill". A canvas
//     slot carries no such value - UCanvasPanelSlot has neither SetPadding nor the two alignment
//     setters, and IR Rules §8.4 gives it anchor, offsets, alignment and zOrder - so the fill is stated
//     as the anchors it means (min (0,0) to max (1,1)) on both sides. The bridge refuses padding,
//     hAlign and vAlign on a canvas slot outright, and align: Fill with INVALID_SLOT_ALIGN.
//
// IR snapshot (VerifyIrSnapshot) - the mis-click comparison - is inserted here on the user's naming
// of this file (collaboration spec section 9: only once the user points at the file). Three points per
// question: the A-side self baseline, the B-side self baseline, and the A/B parity once B is saved.
// On top of that pattern this file takes one extra self baseline, Umg_SubRef_Panel: a question's input
// asset is not covered by the domain's three-point shape, but it is the one asset here that could most
// easily be damaged from a distance - a cross-blueprint reference is exactly the shape where editing the
// referencing tree can reach into the referenced page.
// Question 4's parity call also sits later than the pattern would suggest (after that question's refused
// write rather than straight under the B-side save) because the parity call re-reads the A asset: placed
// after the refusal, a leak from that attempt shows up as a mismatch instead of passing unseen.
// The shared snapshot gate counts a widget tree as content (CountContentUnits), so a UMG definition is
// compared on its widgetTree rather than being refused for having no graph nodes.
// =========================================================================

public sealed class Umg_SwitcherNamedSlotReference : ITestCase
{
    public string Name => "UMG WidgetSwitcher NamedSlot Cross-Blueprint Reference (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 136;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_SwitcherPages(ctx);
        BuildQ2_SiblingAppendAnd(ctx);
        BuildQ3_NamedSlotContent(ctx);
        BuildQ4_CrossBlueprintReference(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: WidgetSwitcher - pages, active index, page content
    // =====================================================================

    private static void BuildQ1_SwitcherPages(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Switch1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Switch1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "WidgetSwitcher", name = "Pages",
        }), "added", "add_widget_child WidgetSwitcher Pages");

        foreach (string page in new[] { "Page0", "Page1", "Page2" })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a1, @class = "VerticalBox", name = page, parent = "Pages",
            }), "added", $"add_widget_child VerticalBox {page} under Pages");
        }

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Pages", property = "ActiveWidgetIndex", value = 1,
        }), "set", "set_component_property Pages ActiveWidgetIndex=1");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "Page1Title", parent = "Page1",
        }), "added", "add_widget_child TextBlock Page1Title under Page1");
        SetWidgetText(ctx, a1, "Page1Title", "UmgSwitch1", "Inventory");

        // the doc's DSL writes these two slot shapes but its step list omits them; the A side takes
        // them on so that both channels describe one tree (see the header note)
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1,
            widget = "Page0",
            property = "padding",
            value = new { left = 8.0, top = 8.0, right = 8.0, bottom = 8.0 },
        }), "set", "set_widget_slot_property Page0 padding=(8,8,8,8)");

        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "Page1", property = "hAlign", value = "HAlign_Center",
        }), "set", "set_widget_slot_property Page1 hAlign=HAlign_Center");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "Page1", property = "vAlign", value = "VAlign_Top",
        }), "set", "set_widget_slot_property Page1 vAlign=VAlign_Top");

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);   // A-side self baseline
        // the doc's step 8: Pages has three children, in the order added. ActiveWidgetIndex
        // addresses existing pages only - neither channel writes an out-of-range index

        // -- B-side: DSL --
        const string b1 = "/Game/Tests/UE5_0/Umg_Switch1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Switch1_B");
        VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a1, b1, "Page0", slot: true);
        ExpectSameWidgetIr(ctx, a1, b1, "Page1", slot: true);
    }

    // =====================================================================
    // Q2: And(...) - one slot description spread over sibling children
    // =====================================================================

    private static void BuildQ2_SiblingAppendAnd(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Switch2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Switch2_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "WidgetSwitcher", name = "Pages",
        }), "added", "add_widget_child WidgetSwitcher Pages");

        // And(child) copies the slot attributes onto each later child, so the step channel writes
        // the same padding to all three - that equivalence is the question
        foreach (string page in new[] { "PageA", "PageB", "PageC" })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a2, @class = "Border", name = page, parent = "Pages",
            }), "added", $"add_widget_child Border {page} under Pages");

            StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
            {
                path = a2,
                widget = page,
                property = "padding",
                value = new { left = 4.0, top = 4.0, right = 4.0, bottom = 4.0 },
            }), "set", $"set_widget_slot_property {page} padding=(4,4,4,4)");
        }

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL, the And() spelling --
        const string b2 = "/Game/Tests/UE5_0/Umg_Switch2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Switch2_B");
        VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
        // three children sharing one padding must read back identically to the step-by-step version,
        // otherwise the two spellings the grammar offers are not interchangeable
        foreach (string page in new[] { "PageA", "PageB", "PageC" })
        {
            ExpectSameWidgetIr(ctx, a2, b2, page, slot: true);
        }
    }

    // =====================================================================
    // Q3: NamedSlot - identity through the widget name, content through the tree
    // =====================================================================

    private static void BuildQ3_NamedSlotContent(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Named1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Named1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "NamedSlot", name = "HeaderSlot", parent = "Root",
        }), "added", "add_widget_child NamedSlot HeaderSlot under Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "TextBlock", name = "HeaderContent", parent = "HeaderSlot",
        }), "added", "add_widget_child TextBlock HeaderContent inside HeaderSlot");

        SetWidgetText(ctx, a3, "HeaderContent", "UmgNamed1", "Slot content");

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // UNamedSlot has no reflected slot-name property in 5.0.3: the name is the widget name, and
        // a property of that description must be refused rather than invented
        var slotName = EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "HeaderSlot", property = "SlotName", value = "Header",
        });
        ctx.AssertTrue(!GetBool(slotName, "set"),
            "UNamedSlot declares no reflected slot-name property in 5.0.3 (its identity is the " +
            $"widget Name), yet SlotName was accepted for {a3}: {slotName.ToJsonString()}");

        // -- B-side: DSL --
        const string b3 = "/Game/Tests/UE5_0/Umg_Named1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Named1_B");
        VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (re-reads a3, so the refused SlotName write above is covered)
        ExpectSameWidgetIr(ctx, a3, b3, "HeaderContent");
    }

    // =====================================================================
    // Q4: a tree node that references another widget blueprint
    // =====================================================================

    private static void BuildQ4_CrossBlueprintReference(TestContext ctx)
    {
        const string panel = "/Game/Tests/UE5_0/Umg_SubRef_Panel";
        const string a4 = "/Game/Tests/UE5_0/Umg_SubRef_A";
        const string b4 = "/Game/Tests/UE5_0/Umg_SubRef_B";

        // step 1: the referenced blueprint, built by the doc's own steps
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = panel, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_SubRef_Panel");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = panel, @class = "CanvasPanel", name = "SubRoot",
        }), "added", "add_widget_child CanvasPanel SubRoot");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = panel, @class = "TextBlock", name = "SubText", parent = "SubRoot",
        }), "added", "add_widget_child TextBlock SubText under SubRoot");

        CompileAndSave(ctx, panel);
        VerifyIrSnapshot(ctx, panel);   // input asset: the referenced page must survive what the referencing trees do

        // steps 2-3: the referencing blueprint, created ONCE - by the batch Asset IR itself.
        // WidgetBlueprintReference is an IR marker rather than an engine class name, so this half stays
        // on the Asset IR channel (add_widget_child underneath resolves the referenced blueprint's asset
        // path to its generated class). This question used to call create_blueprint here and then send
        // mode=create at the same path; that duplicate slipped past the old registry-only existence
        // check and the create path destroyed and rebuilt the live asset, producing a package whose every
        // object carried RF_Transient - which IsAsset() rejects, so no save could write it. A duplicate
        // create is now refused with ASSET_ALREADY_EXISTS instead, and one creation is what an A/B
        // question needs anyway. The envelope below is the one SpkTool's translate output prints for this
        // shape, field names and all.
        var direct = EditorCall(ctx, "apply_asset_ir", new
        {
            version = "5.0",
            batch = true,
            assets = new object[]
            {
                new
                {
                    version = "5.0",
                    assetType = "widget_blueprint",
                    path = a4,
                    // the doc's step 3 spells mode=create: the asset was just created empty and the
                    // whole tree is given directly. Update mode takes a patches array instead and
                    // refuses a bare definition (INVALID_PAYLOAD).
                    mode = "create",
                    compile = true,
                    save = false,
                    definition = new
                    {
                        widgetTree = new object[]
                        {
                            new
                            {
                                type = "CanvasPanel",
                                name = "Root",
                                slots = new object[]
                                {
                                    new
                                    {
                                        // A canvas slot has no Fill: filling a cell is an anchor
                                        // statement, so both channels say the stretched anchors. Keyed
                                        // exactly as the translator emits them - the slot key "anchor"
                                        // carrying {min:{x,y},max:{x,y}} (WidgetBlueprintTranslator
                                        // ParseSlotArgs/ParseAnchorValue) - because the bridge reads that
                                        // shape and nothing else. An earlier capture here mixed the two
                                        // vocabularies ("anchors" holding "minimum"/"maximum"), which the
                                        // slot writer refused as INVALID_VALUE while the asset still
                                        // saved, so the two channels had silently different layouts.
                                        anchor = new
                                        {
                                            min = new { x = 0.0, y = 0.0 },
                                            max = new { x = 1.0, y = 1.0 },
                                        },
                                        widget = new
                                        {
                                            type = "WidgetBlueprintReference",
                                            name = "SubPanel",
                                            assetPath = panel,
                                        },
                                    },
                                },
                            },
                        },
                        graphs = Array.Empty<object>(),
                    },
                },
            },
        });
        ctx.AssertTrue(GetBool(direct, "success"),
            $"apply_asset_ir could not place the WidgetBlueprintReference node into {a4}: " +
            $"{direct.ToJsonString()}");

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);   // A-side self baseline
        // step 5: the reference carries its path and does not expand the other tree
        var refNode = FindWidgetNode(ReadWidgetTree(ctx, a4), "SubPanel");
        ctx.AssertTrue(refNode is not null,
            $"{a4}: no SubPanel node in the read-back tree - the reference did not land");
        ctx.AssertTrue((refNode!["assetPath"]?.GetValue<string>() ?? "") == panel,
            $"{a4}: SubPanel carries assetPath={refNode["assetPath"]?.ToJsonString()}, expected {panel}");
        ctx.AssertTrue(refNode["slots"] is null && refNode["child"] is null,
            $"{a4}: the reference node expanded the other blueprint's subtree: {refNode.ToJsonString()}");

        // -- B-side: DSL --
        ApplyDsl(ctx, $$"""
[WidgetBlueprint(Path = "{{b4}}", Mode = Create)]
public class Umg_SubRef_B
{
    Layout = new CanvasPanel
    {
        Slot(Anchor(new FVector2D(0, 0), new FVector2D(1, 1))).With(
            new WidgetBlueprintReference
            {
                Name = "SubPanel",
                AssetPath = "{{panel}}",
            }
        ),
    };
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_SubRef_B");
        VerifyIrSnapshot(ctx, b4);   // B-side self baseline
        var refB = FindWidgetNode(ReadWidgetTree(ctx, b4), "SubPanel");
        ctx.AssertTrue(refB is not null, $"{b4}: the DSL produced no SubPanel reference node");
        ctx.AssertTrue((refB!["assetPath"]?.GetValue<string>() ?? "") == panel,
            $"{b4}: SubPanel carries assetPath={refB["assetPath"]?.ToJsonString()}, expected {panel}");
        ExpectSameWidgetIr(ctx, a4, b4, "SubPanel");

        // a reference to an asset that does not exist must be visible as such on both channels -
        // FObjectProperty::ImportText is known to answer without checking, so the read-back is what
        // settles it, and the missing "asset reference not found" code stays a documented gap
        var dangling = EditorCall(ctx, "set_component_property", new
        {
            path = a4, component = "SubPanel", property = "AssetPath",
            value = "/Game/Tests/UE5_0/Umg_Does_Not_Exist",
        });
        ctx.AssertTrue(!GetBool(dangling, "set"),
            "WidgetBlueprintReference is an IR marker with no AssetPath widget property to patch, yet " +
            $"set_component_property accepted it for {a4}: {dangling.ToJsonString()}");

        // A/B parity last, after every attempt this question makes on the A asset: the parity call re-reads
        // a4, so a refused write that leaked anything would be reported here instead of passing unseen.
        VerifyIrSnapshot(ctx, a4, b4);   // A/B parity (both saved above)
    }
}
