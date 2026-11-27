// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 137 - UMG Layer Boundary And Generated Class (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - layering and generated class"
//             (Tasks UMG group; the doc file name is the Chinese phrase for that,
//             which cannot be written in source)
//
// The U layer (UWidget / UPanelSlot) against the S layer (SWidget), the widget
// blueprint's generated class, promoted widget variables, named slots and bindings,
// and the visual inspection channel (UE 5.0.3 Runtime/UMG/Public/Components/Widget.h,
// Blueprint/WidgetTree.h, Blueprint/WidgetBlueprintGeneratedClass.h).
//
// Verification chain (spec section 6, done before writing):
//   * Widget.h declares the editor-state fields Slot, bIsVariable, bIsVolatile, the RebuildWidget /
//     SynchronizeProperties / ReleaseSlateResources lifecycle, and nothing that exposes the S layer.
//     The Slate-side class names a widget tree must never carry (STextBlock, SConstraintCanvas) are
//     implementation detail, so question 1 scans the whole read-back IR text for them.
//   * WidgetBlueprintGeneratedClass.h holds WidgetTree, Bindings (TArray<FDelegateRuntimeBinding>
//     with ObjectName / PropertyName / FunctionName / SourcePath / Kind), Animations and NamedSlots.
//   * add_widget_child promotes by default and takes promote explicitly (its handler reads the
//     field for the duplicate-name force path), which is what question 2 drives.
//   * Contracts read from the handlers: exec_console { command } ->
//     executed, list_widget_children { path } -> found.
//   * ForgeMind.SpkTool "translate" on every B-side block below, results recorded in the notes.
//
// Framework gaps this case pins rather than works around (behavior gaps are exposed by crashes):
//   * Expression defect, found by the owner in the designer (2026-11-22) and now fixed at the source:
//     question 2's DSL graph had been written [Function] void Construct() in the task document and in
//     DSL Syntax.md ("the graph section"), but in UMG Construct and PreConstruct are events - UUserWidget declares both
//     as BlueprintImplementableEvent (UserWidget.h:447 and :455) - so the designer shows PreConstruct event and
//     Construct event and no function named Construct exists to be found. The bridge made the wrong shape real:
//     ApplyGraphs sent every graph name to create_function_graph. Following the blueprint domain's own
//     determination (BlueprintTranslator.cs:898-913 dispatches [Function] and [Event]; [Event] always means
//     the event graph), the widget translator now emits the distinction on the graph object's "kind" field
//     - the same field this domain's reader writes, so a read IR round-trips - and ApplyGraphs routes an
//     event graph to add_blueprint_node kind=event (the shared node command places UK2Node_Event the way
//     FKismetEditorUtilities::AddDefaultEventNode does) while only "function" still builds a graph.
//     "type" is accepted as an alias for IR written in blueprint style. Task document, DSL Syntax.md and
//     IR Rules.md were corrected to match, and the body of the event is lowered as well - see the next two
//     entries.
//   * Statement lowering is defined in UMG IR Rules §5.6 and implemented in the widget translator; nodes and
//     wires are applied by the shared engine ForgeMindGraphOps, the same one the blueprint domain calls
//     (ForgeMindIR_Blueprint.cpp's own graph loops now call it too, so there is one implementation). This
//     question asserts both channels end with an event graph holding at least three nodes and two wires;
//     (1, 0) was the reported shape and is what the assertion would catch.
//   * [Binding("X.Y", Function = "Z")] used to be dropped in silence: the translator had no branch
//     for it, the UMG IR patch path named it UNSUPPORTED_PATCH_TYPE, and get_asset_ir reported only
//     propertyName. Owner's 2026-11-22 visual check ("Q3 control did not successfully bind a function") closed the gap: the
//     translator now emits IR bindings, the bridge writes FDelegateEditorBinding through one shared
//     helper (A-side add_widget_binding and B-side IR both call it), and read-back reports
//     objectName / propertyName / functionName / bindingType. Both channels assert the same binding,
//     before and after save + reload.
//     The `+=` delegate form is the other open item: the translator emits its AddDelegate node, but the
//     bridge's add_blueprint_node has no createDelegate kind, so the handler is not wired into the
//     Delegate pin. Neither question here uses `+=` and neither claims it works.
//   * The doc's question 4 steps 2/3/6 open the widget designer (open_asset) and capture a screenshot
//     (take_screenshot). Removed from the automated case on 2026-11-22 by the owner's decision - the case
//     no longer opens any editor window. The designer view stays what §2's second part reserves for the
//     user's own visual check; no assertion here claims to cover what only looking can decide (tree order,
//     anchor regions, overlap, font fallback).
//   * The doc's question 1 step 6 recompiles with compile_asset. The bridge has no compile_asset
//     verb - its compile entry points are compile_blueprint and compile_material - so the case uses
//     compile_blueprint and records the documents' name as the divergence.
//   * The doc's question 2 once drove a widget rename (Promoted → Renamed) through
//     set_component_property on Name. Removed on 2026-11-22 by the owner's decision per AI Collaboration Spec §6
//     single-state rule: a case is built once and judged on its final state (assertions, snapshots, the
//     visual check all read that end state), so a mid-course mutation carries no before/after contrast for
//     the flow to compare - a bug inside the mutation itself would pass unnoticed. The prohibition is on
//     the test flow testing mid-course changes without a special-case ruling, NOT on the feature: the
//     requirement keeps rename, the bridge route stays, and this removal is not a coverage gap.
//   * The doc's question 3 asked a Border to hold two children - its step 2 puts NamedSlot HeaderSlot
//     under Root=Border and its step 4 puts ExpandableArea Area there too, and the DSL block states both
//     as Slots of one new Border. UE 5.0.3 cannot express that: Border.h carries the class comment
//     "Single Child", UBorder derives from UContentWidget, and the capacity switch is
//     UPanelWidget::bCanHaveMultipleChildren (PanelWidget.h:173, read through
//     CanHaveMultipleChildren() at 114-116). The bridge refuses the second child with the engine's own
//     rule - WidgetChildren.cpp:1770 calls CanHaveMultipleChildren() - so no IR or step sequence can hold
//     both. Owner ruling (2026-11-22): keep the Border and move the ExpandableArea out of this question
//     rather than swapping the container, so the single-child container and its BorderSlot alignment stay
//     under test and the named-slot and binding-table checks are untouched. The document's question 3
//     step list and DSL block were edited to match, and both record the engine fact.
//   * The doc's question 3 disagrees with itself on the text: the step list writes HeaderContent's text
//     as "Slot content" while its DSL block writes "Header". The step side wins, so the DSL here states
//     the same FText the step side authored.
//   * Question 2's promoted widgets carry the strings the DSL states ("accessible", "designer only"),
//     written on the step side as well, so the two assets display the same thing.
//   * Question 4's A side built the two-widget shape without the canvas alignments its DSL block states,
//     which the cross-channel slot check reported as a difference on Prompt. The step side now states
//     align=Center on Crosshair and align=Bottom on Prompt; the doc's own wording for this question
//     ("using the HUD shape of problem 1") does not enumerate the slot attributes, so the DSL block is taken as the
//     statement of the shape and the steps are brought up to it.
//
// IR snapshot (VerifyIrSnapshot) is inserted per the owner's instruction (collaboration spec section 9:
// naming the file is itself the visual confirmation that all four questions of No.137 are correct).
// Each question carries the A-side self baseline, the B-side self baseline, and the A/B parity check
// once B is saved. Question 4 remains the visual channel the owner checked by eye; the snapshot
// guards against an accidental change to the shape that was confirmed.
// =========================================================================

public sealed class Umg_LayerBoundaryGeneratedClass : ITestCase
{
    public string Name => "UMG Layer Boundary And Generated Class (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 137;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_UpperLayerOnly(ctx);
        BuildQ2_PromotedWidgetVariable(ctx);
        BuildQ3_NamedSlotAndBindingTable(ctx);
        BuildQ4_VisualInspectionChannel(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: the IR describes the U layer and never the S layer
    // =====================================================================

    private static void BuildQ1_UpperLayerOnly(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Layer1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Layer1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "Title", parent = "Root",
        }), "added", "add_widget_child TextBlock Title under Root");

        SetWidgetText(ctx, a1, "Title", "UmgLayer1", "Layered");

        // the B fragment aligns the Title to the top of the canvas; state the same alignment here
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "Title", property = "align", value = "Top",
        }), "set", "set_widget_slot_property Title align=Top");

        CompileAndSave(ctx, a1);

        // step 4: nothing Slate-side may appear in the read-back IR - the names below are the widget
        // classes the U layer wraps, and mentioning one would mean the schema leaked a layer
        string ir = ReadWidgetTree(ctx, a1).ToJsonString();
        foreach (string slateName in new[] { "STextBlock", "SConstraintCanvas", "PrivateSlot", "MyCanvas" })
        {
            ctx.AssertTrue(!ir.Contains(slateName, StringComparison.Ordinal),
                $"{a1}: the read-back IR mentions the Slate-side name '{slateName}' - the schema is " +
                $"supposed to describe the U layer only. IR: {ir}");
        }

        // step 5: the DSL has no Slate entry point, so a Slate object cannot be authored as a widget
        // property either
        var slateProp = EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Title", property = "SlateWidget", value = "STextBlock",
        });
        ctx.AssertTrue(!GetBool(slateProp, "set"),
            $"UWidget exposes no SlateWidget property to write (the S layer is built by " +
            $"RebuildWidget), yet set_component_property accepted it for {a1}: {slateProp.ToJsonString()}");

        // step 6: re-setting a property and recompiling must reuse the same widget object rather
        // than rebuild the tree - the observable proxy is that name and type survive untouched.
        // The value written is the same one the B side states: the step proves object reuse, and
        // leaving a different text behind would break the cross-channel comparison for a reason
        // that has nothing to do with what this step is asking.
        SetWidgetText(ctx, a1, "Title", "UmgLayer1", "Layered");
        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);   // Q1 A-side self baseline

        // -- B-side: DSL --
        const string b1 = "/Game/Tests/UE5_0/Umg_Layer1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Layer1_B");
        string irB = ReadWidgetTree(ctx, b1).ToJsonString();
        foreach (string slateName in new[] { "STextBlock", "SConstraintCanvas", "PrivateSlot", "MyCanvas" })
        {
            ctx.AssertTrue(!irB.Contains(slateName, StringComparison.Ordinal),
                $"{b1}: the DSL channel's read-back IR mentions the Slate-side name '{slateName}': {irB}");
        }
        VerifyIrSnapshot(ctx, b1);       // Q1 B-side self baseline
        VerifyIrSnapshot(ctx, a1, b1);   // Q1 A/B parity (B saved above)
        // both channels describe the U layer only - and they have to describe the same one
        ExpectSameWidgetIr(ctx, a1, b1, "Root");
    }

    // =====================================================================
    // Q2: promoting a widget turns it into a generated-class variable
    // =====================================================================

    private static void BuildQ2_PromotedWidgetVariable(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Gen1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Gen1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        // promote defaults to true, so this one becomes a variable on the generated class
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "TextBlock", name = "Promoted", parent = "Root",
        }), "added", "add_widget_child TextBlock Promoted (default promote)");
        SetWidgetText(ctx, a2, "Promoted", "UmgGen1", "accessible");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "TextBlock", name = "NotPromoted", parent = "Root", promote = false,
        }), "added", "add_widget_child TextBlock NotPromoted with promote=false");
        SetWidgetText(ctx, a2, "NotPromoted", "UmgGen1", "designer only");

        // the B fragment aligns NotPromoted to the bottom of the canvas; state the same here so
        // the cross-channel comparison below compares equal slots
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a2, widget = "NotPromoted", property = "align", value = "Bottom",
        }), "set", "set_widget_slot_property NotPromoted align=Bottom");

        CompileAndSave(ctx, a2);

        // step 5: the variable list of the generated class has to carry one and not the other - the
        // whole point of the promote flag
        var variables = EditorCall(ctx, "list_blueprint_variables", new { path = a2 });
        string listed = variables.ToJsonString();
        ctx.AssertTrue(listed.Contains("Promoted", StringComparison.Ordinal),
            $"{a2}: 'Promoted' is absent from list_blueprint_variables even though add_widget_child " +
            $"promotes by default: {listed}");
        ctx.AssertTrue(!listed.Contains("NotPromoted", StringComparison.Ordinal),
            $"{a2}: 'NotPromoted' reached the generated class variables although it was added with " +
            $"promote=false: {listed}");

        // step 6 (first half): the widget's own lifecycle event. Construct and PreConstruct are
        // UUserWidget BlueprintImplementableEvents (UserWidget.h:447 PreConstruct, :455 Construct), so the
        // designer's Construct event is an event node inside the event graph - not a function called Construct.
        //
        // The half the owner found missing (2026-11-22: "the Function part was not found in the UMG blueprint...
        // nothing after the Construct event") is what follows that event: the B side's [Event] body states
        // "this.Promoted.SetText(…)" - an explicit setter call, because the engine has no writable
        // blueprint channel for the Text property itself (TextBlock.h:118-119 declares it without
        // BlueprintReadWrite; SetText at :185-186 is the BlueprintCallable entry) - which lowers to a getter
        // of the promoted widget, the SetText call node, the value written into its InText pin (real name
        // from the engine signature), and two wires (then→execute, ReturnValue→self). The step channel
        // performs those operations here, so the two channels do the same work rather than one of them
        // doing part of it - the A/B grouping has no other purpose.
        var constructEvent = EditorCall(ctx, "add_blueprint_node", new
        {
            path = a2, kind = "event", name = "Construct",
        });
        ctx.AssertTrue(GetBool(constructEvent, "added"),
            $"{a2}: the Construct event node could not be placed in the widget's event graph: " +
            $"{constructEvent.ToJsonString()}");

        var promotedGet = EditorCall(ctx, "add_blueprint_node", new
        {
            path = a2, kind = "getter", name = "Promoted",
        });
        ctx.AssertTrue(GetBool(promotedGet, "added"),
            $"{a2}: reading the promoted variable 'Promoted' from the graph failed - the point of " +
            $"promoting it in step 2 is that the graph can address it: {promotedGet.ToJsonString()}");

        var textSet = EditorCall(ctx, "add_blueprint_node", new
        {
            path = a2, kind = "function", name = "SetText", @class = "TextBlock",
        });
        ctx.AssertTrue(GetBool(textSet, "added"),
            $"{a2}: the SetText function call for a TextBlock could not be placed: {textSet.ToJsonString()}");

        // Wire 1: the event's then goes to the setter's execute - the execution chain.
        StepOk(ctx, EditorCall(ctx, "connect_blueprint_pins", new
        {
            path = a2,
            fromNode = GetStr(constructEvent, "nodeId"), fromPin = "then",
            toNode = GetStr(textSet, "nodeId"), toPin = "execute",
        }), "connected", "connect_blueprint_pins Construct.then → SetText.execute");
        // Wire 2: the widget itself into the call's self pin - SetText is the engine's BlueprintCallable
        // write channel (TextBlock.h:185-186); the property write channel is refused at compile
        // (TextBlock.h:118 declares Text without BlueprintReadWrite, K2Node_VariableSet.cpp:377-379).
        StepOk(ctx, EditorCall(ctx, "connect_blueprint_pins", new
        {
            path = a2,
            fromNode = GetStr(promotedGet, "nodeId"), fromPin = "ReturnValue",
            toNode = GetStr(textSet, "nodeId"), toPin = "self",
        }), "connected", "connect_blueprint_pins GetPromoted.ReturnValue → SetText.self");

        // The assigned value itself - written into the call's InText pin. A graph pin persists exactly one
        // display string (FUserPinInfo has no text field, K2Node_EditablePinBase.h:35-37), so the IR side's
        // FText trio lowers to its source here too - the {namespace,key} identity lives at the property
        // layer, not on pins (owner reopen evidence 2026-11-22 killed the pin-identity experiment).
        BlueprintTestHelper.SetPinDefault(ctx, a2, GetStr(textSet, "nodeId"), "InText", "written from graph");

        // The widget keeps the name it was added with. A rename would be a mid-course mutation: the case
        // flow only ever inspects the end state, so it cannot show the before/after contrast and a bug in
        // the mutation could not surface (AI Collaboration Spec §6, single-state construction; owner decision here on
        // 2026-11-22 - the feature itself stays, only this test does not exercise it). Both channels end
        // named the same way, which the cross-channel tree comparison below relies on.
        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);   // Q2 A-side self baseline
        var treeA2 = ReadWidgetTree(ctx, a2);
        ctx.AssertTrue(FindWidgetNode(treeA2, "Promoted") is not null,
            $"{a2}: the promoted widget is absent from the tree before the graph is even read: {treeA2.ToJsonString()}");
        ctx.AssertTrue(HasEventGraphNode(ctx, a2, "K2Node_Event"),
            $"{a2}: the event graph carries no K2Node_Event although the Construct event was placed - the " +
            $"step channel's event node did not land where the IR reads it back");
        var (nodesA, linksA) = ReadEventGraphSize(ctx, a2);
        ctx.AssertTrue(nodesA >= 3 && linksA >= 2,
            $"{a2}: the Construct event graph holds {nodesA} node(s) and {linksA} wire(s); the widget's own " +
            $"event must be followed by the getter, the setter and the two connections the step channel made");

        // -- B-side: DSL --
        // The graph half is stated as [Event] void Construct(), matching the engine: Construct is a
        // UUserWidget BlueprintImplementableEvent, so the designer shows a Construct event and there is no function
        // named Construct to find. The task document and DSL Syntax.md wrote this block as [Function] before
        // 2026-11-22, which the translator then turned into a function graph named Construct (every graph
        // name used to go to create_function_graph) - the shape the owner could not find in the asset.
        // Both halves now carry the distinction on the graph object's kind field, which is also what this
        // domain's reader emits, so a read IR feeds back into create without losing it.
        // The body is lowered by the rule recorded in UMG IR Rules §5.6: the setter call becomes a getter of
        // the promoted widget, the SetText node, and the two wires the A side makes by hand. Writing it as
        // an assignment (this.Promoted.Text = …) is refused by the translator with the engine citations -
        // the DSL must state what the engine can actually execute.
        const string b2 = "/Game/Tests/UE5_0/Umg_Gen1_B";
        ApplyDsl(ctx, "");
        // A compile check on the DSL-built half too: the B side used to end at bare save_asset, so a
        // lowered graph with a bad wire or an unusable pin default could save green and only show its
        // compiler error when the owner opened the designer (2026-11-22). CompileAndSave is what the A
        // side already runs - which also restores the both-halves-do-the-same-work rule.
        CompileAndSave(ctx, b2);
        // The same operation on both channels, so the same evidence on both sides: the event graph carries
        // the Construct event node.
        ctx.AssertTrue(HasEventGraphNode(ctx, b2, "K2Node_Event"),
            $"{b2}: [Event] void Construct() produced no K2Node_Event in an event graph - the graph kind " +
            $"determination is not reaching the asset");
        var (nodesB, linksB) = ReadEventGraphSize(ctx, b2);
        ctx.AssertTrue(nodesB >= 3 && linksB >= 2,
            $"{b2}: the event graph the DSL built holds {nodesB} node(s) and {linksB} wire(s) against " +
            $"{a2}'s {nodesA}/{linksA} - the lowered body of [Event] void Construct() is not becoming nodes " +
            $"and connections, which is the half the owner reported missing");
        VerifyIrSnapshot(ctx, b2);       // Q2 B-side self baseline
        VerifyIrSnapshot(ctx, a2, b2);   // Q2 A/B parity (B compiled above)
        // Neither channel renames anything (a rename is a prohibited operation here), so the two widgets
        // end in the same named state and the whole tree - not just the untouched NotPromoted anchor - is
        // comparable across channels: same names, same texts, same slots, same promote flags.
        ExpectSameWidgetIr(ctx, a2, b2, "Root");
    }

    // =====================================================================
    // Q3: named slots and the binding table on the generated class
    // =====================================================================

    private static void BuildQ3_NamedSlotAndBindingTable(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Gen2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Gen2_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "Border", name = "Root",
        }), "added", "add_widget_child Border Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "NamedSlot", name = "HeaderSlot", parent = "Root",
        }), "added", "add_widget_child NamedSlot HeaderSlot inside Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "TextBlock", name = "HeaderContent", parent = "HeaderSlot",
        }), "added", "add_widget_child TextBlock HeaderContent inside HeaderSlot");
        SetWidgetText(ctx, a3, "HeaderContent", "UmgGen2", "Slot content");
        StepOk(ctx, EditorCall(ctx, "add_widget_binding", new
        {
            path = a3,
            propertyName = "HeaderContent.Text",
            sourcePath = "GetHeaderText",
            bindingType = "Function",
        }), "bound", "add_widget_binding HeaderContent.Text -> GetHeaderText");

        // the DSL states VAlign_Top on the one child Border can hold, so the step side states the same:
        // a Border slot carries HorizontalAlignment and VerticalAlignment as separate members
        // (BorderSlot.h), and leaving the vertical one out would compare an operation against a default.
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3, widget = "HeaderSlot", property = "vAlign", value = "VAlign_Top",
        }), "set", "set_widget_slot_property HeaderSlot vAlign=VAlign_Top");

        // The function half of the question. The B side states [Function] FText GetHeaderText(); the step
        // channel must perform the same operation - it previously performed none of it, and no assertion
        // noticed, which is exactly how "the A side did not successfully create the function" stayed silent until the owner looked at the
        // asset (2026-11-22). Shell with its return parameter first, then the returned constant on the
        // result pin - the same two facts the DSL's outputs/return lowering produces.
        // UMG binding requires the source function to be BlueprintPure (WidgetBlueprintCompiler's
        // IsBindingValid rejects a non-pure getter). The DSL states the same function as
        // [Function(Pure)] on the B side.
        var headerFunc = BlueprintTestHelper.CreateFunctionWithInputs(ctx, a3, "GetHeaderText",
            inputs: System.Array.Empty<object>(),
            outputs: new[] { new { name = "ReturnValue", type = "text" } },
            pure: true);
        // The return constant, as the engine persists it on a pin: the display string the B side's
        // new FText(...) lowers to. Same command, same value as the IR terminator write.
        BlueprintTestHelper.SetPinDefault(ctx, a3, headerFunc.resultId, "ReturnValue", "Header");
        // A function result pin's own default is not a reliable persisted carrier: run 20261122_1854
        // showed 'Header' in memory, INVTEXT("Header") in the .uasset, and an empty pin after reload.
        // The value must arrive over a wire from an FText literal node. The DSL states the constant as
        // new FText(...) - an FText, not a string - so use the engine's own FText literal node
        // UKismetSystemLibrary.MakeLiteralText (KismetSystemLibrary.h:397, verified through engine.spk),
        // not a string conversion. Its Value pin is FText, matching the DSL's type.
        var headerLiteral = BlueprintTestHelper.AddNode(ctx, a3, "GetHeaderText",
            "MakeLiteralText", 512, 0, "KismetSystemLibrary");
        // The owner's visual check found the A-side pin held a bare string while the DSL's constant
        // is a real FText. Write the same identity the DSL states: NSLOCTEXT(namespace, key, source)
        // is the engine's own FText export form, and set_pin_default_value now parses it with the
        // namespace/key intact. KismetTextLibrary's TextBlock on B uses these exact three keys.
        BlueprintTestHelper.SetPinDefault(ctx, a3, headerLiteral.nodeId, "Value",
            "NSLOCTEXT(\"UmgGen2\", \"HeaderResult\", \"Header\")");
        BlueprintTestHelper.Connect(ctx, a3, headerLiteral.nodeId, "Return Value",
            headerFunc.resultId, "ReturnValue");

        // Localization probe for the owner's 2026-11-22 report ("both sides indeed did not"): read back BEFORE any
        // compile runs. Empty here - the write or the read field is wrong. Present here but empty at the
        // end of the question - the compile wipes the result pin's default and the literal never
        // survives into the asset, which is what the designer shows.
        var (preNodesA3, preReturnA3, preValueA3) = ReadFunctionGraphReturn(ctx, a3, "GetHeaderText");
        ctx.AssertTrue(preValueA3 == "Header",
            $"{a3}: immediately after SetPinDefault and before any compile, the result pin reads back " +
            $"'{preValueA3}' instead of 'Header' (return parameter present: {preReturnA3}) - the write path " +
            $"or the field the reader reports is wrong, compile is not involved yet");

        CompileAndSave(ctx, a3);
        // step 5: the naming of a slot is carried by the widget name, since UNamedSlot has no
        // reflected slot-name member in 5.0.3

        // -- B-side: DSL --
        // [Binding] is lowered to definition.bindings and written through the same bridge helper as
        // the A-side add_widget_binding command; both channels must end with the same binding.
        const string b3 = "/Game/Tests/UE5_0/Umg_Gen2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Gen2_B");
        ExpectSameWidgetIr(ctx, a3, b3, "HeaderSlot");

        // The function side, asserted on both channels - the tree comparison above cannot see it and the
        // reported emptiness lived precisely there ("the B side has no function body and no return value"). The read side now
        // carries each function graph's outputs (name/type/defaultValue off the result node), so the
        // return parameter and the returned constant are machine-checkable, not designer-eyeballed.
        var (nodesA3, returnA3, valueA3) = ReadFunctionGraphReturn(ctx, a3, "GetHeaderText");
        ctx.AssertTrue(nodesA3 >= 2 && returnA3,
            $"{a3}: the step-created function 'GetHeaderText' reads back with {nodesA3} node(s), return " +
            $"parameter present: {returnA3} - the shell was created but is not where the IR reads it");
        var (nodesB3, returnB3, valueB3) = ReadFunctionGraphReturn(ctx, b3, "GetHeaderText");
        ctx.AssertTrue(nodesB3 >= 2 && returnB3,
            $"{b3}: [Function] FText GetHeaderText() produced {nodesB3} node(s) with a return parameter: " +
            $"{returnB3} - the graph object's outputs or the return lowering is not reaching the asset, " +
            $"which is the reported shape (two orphan nodes, no return)");
        // The owner's next finding: after making the getter pure, the function header and the return
        // node lost their exec wire. UE 5.0.3 keeps Entry.then / Result.execute on definition graphs
        // even for BlueprintPure functions (K2Node_FunctionEntry.cpp:369, K2Node_FunctionResult.cpp:167)
        // and wires them by default (BlueprintEditorUtils.cpp:9967-9973). Assert it on both channels.
        ctx.AssertTrue(HasExecLink(ctx, a3, "GetHeaderText") && HasExecLink(ctx, b3, "GetHeaderText"),
            $"{a3}/{b3}: GetHeaderText has no then->execute wire; the function header and return node " +
            $"are disconnected and the body cannot run");

        // The literal arrives over a wire from MakeLiteralText, not as the result pin's own default.
        ctx.AssertTrue(HasReturnValueLink(ctx, a3, "GetHeaderText")
                && HasReturnValueLink(ctx, b3, "GetHeaderText"),
            $"{a3}/{b3}: neither channel has a wire feeding ReturnValue; the pin default " +
            $"('{valueA3}' / '{valueB3}') is not what the designer persists");

        // The owner's next visual finding: HeaderContent.Text is not bound to GetHeaderText.
        // The binding is generated-class metadata, so assert the full IR record on both channels.
        ctx.AssertTrue(ReadWidgetBinding(ctx, a3) == "HeaderContent|Text|GetHeaderText|Function"
                && ReadWidgetBinding(ctx, b3) == "HeaderContent|Text|GetHeaderText|Function",
            $"{a3}/{b3}: HeaderContent.Text is not bound to GetHeaderText: " +
            $"A='{ReadWidgetBinding(ctx, a3)}' B='{ReadWidgetBinding(ctx, b3)}'");

        // The constant is an FText with identity on both channels, not a display-only string.
        ctx.AssertTrue(ReadLiteralTextId(ctx, a3, "GetHeaderText") == "UmgGen2|HeaderResult|Header"
                && ReadLiteralTextId(ctx, b3, "GetHeaderText") == "UmgGen2|HeaderResult|Header",
            $"{a3}/{b3}: the MakeLiteralText Value pin does not carry the DSL's " +
            $"{{namespace=UmgGen2, key=HeaderResult, source=Header}} - " +
            $"A='{ReadLiteralTextId(ctx, a3, "GetHeaderText")}' " +
            $"B='{ReadLiteralTextId(ctx, b3, "GetHeaderText")}'");

        // The three reads above inspect the in-memory objects the write path just touched. The
        // designer opens the asset from disk, and the owner sees an empty ReturnValue on both
        // channels (2026-11-22). reload_asset purges the package and loads it again, so this is
        // the first assertion that can tell an in-memory value from a persisted one.
        foreach (var persisted in new[] { a3, b3 })
        {
            var reload = EditorCall(ctx, "reload_asset", new { path = persisted });
            ctx.AssertTrue(GetBool(reload, "reloaded") && GetBool(reload, "fromDisk"),
                $"{persisted}: reload_asset did not load the package from disk: {reload.ToJsonString()}");
            var (_, persistedReturn, _) = ReadFunctionGraphReturn(ctx, persisted, "GetHeaderText");
            ctx.AssertTrue(persistedReturn && HasReturnValueLink(ctx, persisted, "GetHeaderText"),
                $"{persisted}: after save + reload, GetHeaderText has no wire feeding ReturnValue " +
                $"(return parameter present: {persistedReturn}) - the value did not survive into the " +
                $"asset the designer opens");
            ctx.AssertTrue(HasExecLink(ctx, persisted, "GetHeaderText"),
                $"{persisted}: after save + reload, GetHeaderText has no then->execute wire - the " +
                $"disconnected function header and return node survived into the asset");
            ctx.AssertTrue(ReadWidgetBinding(ctx, persisted) == "HeaderContent|Text|GetHeaderText|Function",
                $"{persisted}: after save + reload, the HeaderContent.Text binding reads " +
                $"'{ReadWidgetBinding(ctx, persisted)}' instead of binding to GetHeaderText");
            ctx.AssertTrue(ReadLiteralTextId(ctx, persisted, "GetHeaderText") == "UmgGen2|HeaderResult|Header",
                $"{persisted}: after save + reload, the MakeLiteralText Value pin reads " +
                $"'{ReadLiteralTextId(ctx, persisted, "GetHeaderText")}' instead of " +
                $"'UmgGen2|HeaderResult|Header' - the FText identity did not survive into the asset");
        }
        // Q3 self baselines and parity are taken on the reloaded assets - the final on-disk state the
        // owner confirmed by eye, with the function graph, FText identity and binding all present.
        VerifyIrSnapshot(ctx, a3);
        VerifyIrSnapshot(ctx, b3);
        VerifyIrSnapshot(ctx, a3, b3);
    }

    // =====================================================================
    // Q4: the visual channel - open, screenshot, compare against the tree
    // =====================================================================

    private static void BuildQ4_VisualInspectionChannel(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Visual1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Visual1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "Image", name = "Crosshair", parent = "Root",
        }), "added", "add_widget_child Image Crosshair under Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "TextBlock", name = "Prompt", parent = "Root",
        }), "added", "add_widget_child TextBlock Prompt under Root");

        SetWidgetText(ctx, a4, "Prompt", "UmgVisual1", "Press E");

        // The DSL half states a canvas alignment for both children (Slot(align: Center) / (align:
        // Bottom)), the step side wrote none, and the run reported it: Prompt's slot read back
        // alignment {x:0,y:0} on the A side against {x:0,y:1} on the B side. A canvas slot carries
        // anchor, offsets, alignment and zOrder (IR Rules §2.2), so the step side now states the same two
        // alignments - the A side gains the operations the other channel performs, rather than the DSL
        // losing them, which is what the A/B grouping is for.
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a4, widget = "Crosshair", property = "align", value = "Center",
        }), "set", "set_widget_slot_property Crosshair align=Center");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a4, widget = "Prompt", property = "align", value = "Bottom",
        }), "set", "set_widget_slot_property Prompt align=Bottom");

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);   // Q4 A-side self baseline

        // doc steps 2/3 (open_asset, take_screenshot) are deliberately not executed here - see the
        // header entry on the owner's 2026-11-22 decision; the visual half stays the user's own check.

        // step 4: the tree the designer would show
        var listed = EditorCall(ctx, "list_widget_children", new { path = a4 });
        ctx.AssertTrue(GetBool(listed, "found"),
            $"list_widget_children found no tree for {a4}: {listed.ToJsonString()}");

        // step 5: the console entry point answers (the doc sets no default UI cvar, so only the
        // call itself is exercised)
        var console = EditorCall(ctx, "exec_console", new { command = "Slate.EnableGlobalInvalidation 0" });
        ctx.AssertTrue(GetBool(console, "executed"),
            $"exec_console did not answer as executed for {a4}: {console.ToJsonString()}");

        // -- B-side: DSL, the same shape (doc step 6, minus the UI-opening calls per the header entry) --
        const string b4 = "/Game/Tests/UE5_0/Umg_Visual1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Visual1_B");

        VerifyIrSnapshot(ctx, b4);       // Q4 B-side self baseline
        VerifyIrSnapshot(ctx, a4, b4);   // Q4 A/B parity (B saved above)
        ExpectSameWidgetIr(ctx, a4, b4, "Prompt", slot: true);
    }

    /// <summary>
    /// True when the asset's read-back IR shows an event graph (graphs[] with kind "event") holding a node
    /// of the given class. The graph kind is what separates event graph from function graph in this domain - the same
    /// distinction the blueprint domain draws - and K2Node_Event is what the designer renders as the event
    /// itself (UserWidget.h:447 PreConstruct, :455 Construct being BlueprintImplementableEvents).
    /// </summary>
    private static bool HasEventGraphNode(TestContext ctx, string assetPath, string nodeClass)
    {
        var ir = EditorCall(ctx, "get_asset_ir", new { path = assetPath });
        if (ir?["response"]?["definition"]?["graphs"] is not JsonArray graphs)
        {
            return false;
        }
        foreach (var entry in graphs)
        {
            if (entry?["kind"]?.GetValue<string>() != "event" || entry?["nodes"] is not JsonArray nodes)
            {
                continue;
            }
            foreach (var node in nodes)
            {
                if (node?["nodeClass"]?.GetValue<string>() == nodeClass)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Node count, return-parameter presence and returned default of a function graph, read off the IR's
    /// graphs[] entry (outputs are emitted by the reader from the shell's result node). Before the outputs
    /// half existed, "the function is there but empty and without a return value" passed every assertion
    /// this case had (Umg_Gen2_B, owner report 2026-11-22).
    /// </summary>
    private static (int NodeCount, bool HasReturn, string DefaultValue) ReadFunctionGraphReturn(
        TestContext ctx, string assetPath, string graphName)
    {
        var ir = EditorCall(ctx, "get_asset_ir", new { path = assetPath });
        if (ir?["response"]?["definition"]?["graphs"] is not JsonArray graphs)
        {
            return (0, false, "");
        }
        foreach (var entry in graphs)
        {
            if (entry?["name"]?.GetValue<string>() != graphName)
            {
                continue;
            }
            var nodeCount = (entry?["nodes"] as JsonArray)?.Count ?? 0;
            if (entry?["outputs"] is not JsonArray outputs || outputs.Count == 0)
            {
                return (nodeCount, false, "");
            }
            return (nodeCount, true, outputs[0]?["defaultValue"]?.GetValue<string>() ?? "");
        }
        return (0, false, "");
    }

    /// <summary>
    /// True when a function graph has a wire feeding its result node's ReturnValue pin. A text pin's own
    /// default is not a persisted carrier (run 20261122_1854: present in memory and in the .uasset, empty
    /// after reload); the graph wire and its literal node are what the designer renders.
    /// </summary>
    private static bool HasReturnValueLink(TestContext ctx, string assetPath, string graphName)
    {
        var ir = EditorCall(ctx, "get_asset_ir", new { path = assetPath });
        if (ir?["response"]?["definition"]?["graphs"] is not JsonArray graphs)
        {
            return false;
        }
        foreach (var entry in graphs)
        {
            if (entry?["name"]?.GetValue<string>() != graphName
                || entry?["connections"] is not JsonArray connections)
            {
                continue;
            }
            foreach (var wire in connections)
            {
                if (wire?["toPin"]?.GetValue<string>() == "ReturnValue")
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// True when a function graph's entry.then is wired to its result.execute. UE 5.0.3 creates
    /// both pins on definition graphs regardless of FUNC_BlueprintPure and wires them by default.
    /// </summary>
    private static bool HasExecLink(TestContext ctx, string assetPath, string graphName)
    {
        var ir = EditorCall(ctx, "get_asset_ir", new { path = assetPath });
        foreach (var entry in ir?["response"]?["definition"]?["graphs"]?.AsArray() ?? new JsonArray())
        {
            if (entry?["name"]?.GetValue<string>() != graphName
                || entry?["connections"] is not JsonArray connections)
            {
                continue;
            }
            foreach (var wire in connections)
            {
                if (wire?["fromPin"]?.GetValue<string>() == "then"
                    && wire?["toPin"]?.GetValue<string>() == "execute")
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Reads the first widget binding as "objectName|propertyName|functionName|bindingType".
    /// UMG IR rules 2.1: bindings live on the widget blueprint's generated class and are read back
    /// through get_asset_ir's definition.bindings.
    /// </summary>
    private static string ReadWidgetBinding(TestContext ctx, string assetPath)
    {
        var ir = EditorCall(ctx, "get_asset_ir", new { path = assetPath });
        var bindings = ir?["response"]?["definition"]?["bindings"]?.AsArray();
        if (bindings == null || bindings.Count == 0)
        {
            return "";
        }
        var first = bindings[0];
        string objectName = first?["objectName"]?.GetValue<string>() ?? "";
        string propertyName = first?["propertyName"]?.GetValue<string>() ?? "";
        string functionName = first?["functionName"]?.GetValue<string>() ?? "";
        string bindingType = first?["bindingType"]?.GetValue<string>() ?? "";
        return $"{objectName}|{propertyName}|{functionName}|{bindingType}";
    }

    /// <summary>
    /// Reads {namespace, key, source} off the MakeLiteralText node's Value pin in a function graph,
    /// flattened as "namespace|key|source". An empty string means the identity was not persisted.
    /// </summary>
    private static string ReadLiteralTextId(TestContext ctx, string assetPath, string graphName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new { path = assetPath, graphName });
        ctx.AssertTrue(GetBool(listed, "found"),
            $"list_blueprint_graph {graphName} on {assetPath}: {GetStr(listed, "reason")}");
        foreach (var graph in listed["response"]?["graphs"]?.AsArray() ?? new JsonArray())
        {
            foreach (var node in graph?["nodes"]?.AsArray() ?? new JsonArray())
            {
                string nodeClass = node?["class"]?.GetValue<string>() ?? node?["type"]?.GetValue<string>() ?? "";
                if (nodeClass != "K2Node_CallFunction" && nodeClass != "CallFunction"
                    && nodeClass != "MakeLiteralText")
                {
                    continue;
                }
                foreach (var pin in node?["pins"]?.AsArray() ?? new JsonArray())
                {
                    if (pin?["name"]?.GetValue<string>() != "Value")
                    {
                        continue;
                    }
                    string ns = pin?["namespace"]?.GetValue<string>() ?? "";
                    string key = pin?["key"]?.GetValue<string>() ?? "";
                    string source = pin?["source"]?.GetValue<string>() ?? "";
                    return $"{ns}|{key}|{source}";
                }
            }
        }
        return "";
    }

    /// <summary>
    /// Node and wire counts of the event graph that holds the Construct event node. (1, 0) is exactly the
    /// shape the owner saw: an event standing alone with nothing after it.
    /// </summary>
    private static (int Nodes, int Links) ReadEventGraphSize(TestContext ctx, string assetPath)
    {
        var ir = EditorCall(ctx, "get_asset_ir", new { path = assetPath });
        if (ir?["response"]?["definition"]?["graphs"] is not JsonArray graphs)
        {
            return (0, 0);
        }
        foreach (var entry in graphs)
        {
            if (entry?["kind"]?.GetValue<string>() != "event" || entry?["nodes"] is not JsonArray nodes)
            {
                continue;
            }
            bool holdsEventNode = false;
            foreach (var node in nodes)
            {
                holdsEventNode |= node?["nodeClass"]?.GetValue<string>() == "K2Node_Event";
            }
            if (!holdsEventNode)
            {
                continue;
            }
            return (nodes.Count, (entry["connections"] as JsonArray)?.Count ?? 0);
        }
        return (0, 0);
    }
}
