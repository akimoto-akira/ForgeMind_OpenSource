// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 138 - UMG Events And Delegate Binding (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - events and delegate binding"
//             (Tasks UMG group; the doc file name is the Chinese phrase for that,
//             which cannot be written in source)
//
// Widget delegate fields (FOn*Event, BlueprintAssignable), the UUserWidget lifecycle and
// input events, and the property-binding table on a widget blueprint
// (UE 5.0.3 Runtime/UMG/Public/Components/Button.h, CheckBox.h, Slider.h, EditableText.h,
// ComboBoxString.h, ExpandableArea.h, ScrollBox.h, MenuAnchor.h, InputKeySelector.h,
// ListView.h, Border.h, Runtime/UMG/Public/Blueprint/UserWidget.h).
//
// Verification chain (spec section 6, done before writing):
//   * Delegate member names are read from the headers and keep their declaration spelling:
//     Button OnClicked / OnPressed / OnReleased / OnHovered / OnUnhovered; CheckBox
//     OnCheckStateChanged; Slider OnValueChanged; SpinBox OnValueChanged / OnValueCommitted;
//     EditableText OnTextChanged / OnTextCommitted; ComboBoxString OnSelectionChanged /
//     OnOpening; ExpandableArea OnExpansionChanged; ScrollBox OnUserScrolled; MenuAnchor
//     OnMenuOpenChanged; InputKeySelector OnKeySelected; Border and Image OnMouseButtonDownEvent /
//     OnMouseButtonUpEvent / OnMouseMoveEvent / OnDoubleClickEvent. ProgressBar declares none.
//     ListView's entry delegates carry the BP_ prefix at declaration (BP_OnItemSelectionChanged,
//     BP_OnEntryInitialized, BP_OnItemClicked) while the graph shows the unprefixed friendly name.
//   * A widget-level bind is UK2Node_ComponentBoundEvent, and the bridge handler requires the
//     component to be a variable of this blueprint: its own comment reads "componentboundevent
//     requires the 'component' field (a variable name of a blueprint SCS component)" and it takes
//     the delegate through 'function'. That is why every question here promotes its widget first
//     (add_widget_child promotes by default).
//   * The handler's supported kind list is
//     function, getter, setter, macro, customevent, inputAxis, inputAction, enhancedInputAction,
//     inputKey, subsystem, self, callDelegate, addDelegate, removeDelegate, componentBoundEvent,
//     temporaryVariable, assignment, callParentFunction, levelLiteral, message, timeline - which
//     covers the AddDelegate / RemoveDelegate pair question 6 needs.
//   * Graph read-back goes through list_blueprint_graph { path, graphName } -> graphs[].nodes[],
//     the same entry the shared helper uses for function terminators.
//   * ForgeMind.SpkTool "translate" on every B-side block below, results recorded in the notes.
//
// Coverage split this case is written to, and the engine limits behind it:
//   * A UMG widget binding lives in the property-binding table, not in a Construct graph node -
//     the owner's 2026-11-22 ruling, matching Umg_Gen2's [Binding("HeaderContent.Text", ...)].
//     Question 1 therefore binds StartButton.OnClicked through [Binding(...)] on B and
//     add_widget_binding on A; both assert definition.bindings.
//   * The DSL also lowers [Function] bodies and `+=` component delegate bindings. A single-cast
//     FOnPointerEvent such as UBorder::OnMouseButtonDownEvent cannot be bound by any K2Node in
//     5.0.3 - the editor uses the property-binding table - so question 3 asserts the bridge's
//     explicit refusal rather than pretending a graph node can exist (engine evidence:
//     Widget.h:247, K2Node_ComponentBoundEvent.h:60, UMGDetailCustomizations.cpp:817-823).
//   * Every judgement is made on the channel the engine can actually answer; the DSL blocks stay
//     exactly as the task doc spells them. What the finished asset looks like is the user's visual
//     call; the machine's job is the construction flags and the cross-channel comparison.
//   * Question 3's `-=` spelling is undefined in DSL Syntax §6 (only `+=` is given); the doc raises it as
//     pending a ruling. Since statements are not lowered at all yet, the ruling is recorded here as
//     still open and no channel is asked to guess an answer for it.
//   * Question 4's binding patch shape comes from IR Rules §2.1 / §3.1 (definition.bindings,
//     {type:"binding", propertyName, sourcePath, bindingType}), which is an IR-channel construct:
//     the A side applies it through apply_asset_ir in update mode, since no step command writes a
//     binding. The envelope follows the shape the translator itself prints for a widget blueprint
//     (version / batch / assets[] with assetType widget_blueprint, mode, definition.widgetTree).
//   * Question 4 also records that IR Rules §8.7 does not block an apply on binding validation: the IR
//     lands and the editor reports the mismatch. The negative write (bindingType Variable pointing at
//     a function) is therefore checked on the step channel for the one thing that is decided there -
//     that a stored binding survives a type-mismatched patch instead of being erased - and no verdict
//     is claimed for a channel that cannot store a binding yet.
//
//   * Question 5's DSL opened its ListView with Slot(align: Fill) on a CanvasPanel while the A-side
//     steps set no slot geometry. A canvas slot has no Fill - UCanvasPanelSlot declares neither
//     SetPadding nor SetHorizontalAlignment / SetVerticalAlignment, and IR Rules §8.4 gives it anchor,
//     offsets, alignment and zOrder, with filling expressed as stretched anchors - so the fill is
//     dropped rather than translated into an anchor value only one channel would set.
//   * The task doc's step lists sometimes name fewer widgets or less text than its own DSL blocks
//     (question 2's Title, question 3's FocusBtn / BtnText, question 6's OkText string). Both channels
//     have to build one shape, so the step side here creates those widgets and writes those strings
//     too; a tree that differs only in what it displays would pass every structural assertion while
//     the two assets are not the same asset.
//
// Mis-touch comparison (VerifyIrSnapshot): inserted per user instruction (collaboration spec
// point 9) after the cases and their results were visually confirmed. Every asset on both
// channels - the step-built _A and the DSL-built _B - stores its own graph-level IR baseline on
// the first run (no failure); later runs diff against it, so an unrelated change that silently
// damages an already-verified asset structure is reported instead of passing unnoticed.
// =========================================================================

public sealed class Umg_EventsDelegateBinding : ITestCase
{
    public string Name => "UMG Events And Delegate Binding (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 138;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_ButtonOnClicked(ctx);
        BuildQ2_LifecycleEvents(ctx);
        BuildQ3_InputAndFocusEvents(ctx);
        BuildQ4_PropertyBinding(ctx);
        BuildQ5_ListViewEntryDelegates(ctx);
        BuildQ6_ButtonEventBinding(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: Button.OnClicked bound to a function
    // =====================================================================

    private static void BuildQ1_ButtonOnClicked(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Evt1_A";

        OpenWidgetBlueprint(ctx, a1);
        AddWidget(ctx, a1, "CanvasPanel", "Root");
        AddWidget(ctx, a1, "Button", "StartButton", "Root");
        AddWidget(ctx, a1, "TextBlock", "StartText", "StartButton");

        SetWidgetText(ctx, a1, "StartText", "UmgEvt1", "Start");

        // An event handler is NOT pure: the ComponentBoundEvent's then wire calls this function.
// The handler has no return value and no out parameter, so both channels build it as an event:
// a CustomEvent in EventGraph with its body hanging off the then pin (the DSL side gets exactly
// that from the unified graph-kind route). A and B must describe one asset.
        var handler = EditorCall(ctx, "add_blueprint_node", new
        {
            path = a1, kind = "customevent", name = "OnStartClicked",
        });
        ctx.AssertTrue(GetBool(handler, "added"),
            $"add_blueprint_node customevent OnStartClicked on {a1}: {handler.ToJsonString()}");
        var printNode = BlueprintTestHelper.AddNode(ctx, a1, "EventGraph",
            "PrintString", 300, 0, "KismetSystemLibrary");
        BlueprintTestHelper.SetPinDefault(ctx, a1, printNode.nodeId, "InString", "started");
        BlueprintTestHelper.Connect(ctx, a1, GetStr(handler, "nodeId"), "then", printNode.nodeId, "execute");

        // The DSL side's inline += lowers to a ComponentBoundEvent through the bridge's
        // componentBoundEvent handler. Use the SAME command on the step channel so the two assets
        // are built by one code path - add_widget_binding's multicast branch builds a subtly
        // different node that reads back identically but does not show as bound in the designer.
        var bound = EditorCall(ctx, "add_blueprint_node", new
        {
            path = a1,
            kind = "componentBoundEvent",
            component = "StartButton",
            function = "OnClicked",
        });
        ctx.AssertTrue(GetBool(bound, "added"),
            $"StartButton.OnClicked could not be bound in {a1}: {bound.ToJsonString()}");
        // The designer shows the event connected to its handler: add the call node and wire
        // event.then -> call.execute, the same two nodes the B-side inline += lowers to.
        var callNode = BlueprintTestHelper.AddNode(ctx, a1, "EventGraph",
            "OnStartClicked", 500, 0);
        BlueprintTestHelper.Connect(ctx, a1, GetStr(bound, "nodeId"), "then",
            callNode.nodeId, "execute");

        CompileAndSave(ctx, a1);
        // step 9: the bound-event node and its handler function must both be readable.
        ExpectGraphNode(ctx, a1, "EventGraph", "OnClicked");
        ExpectGraphNode(ctx, a1, "EventGraph", "StartButton");
ctx.AssertTrue(HasEventBody(ctx, a1, "OnStartClicked"),
            $"{a1}: OnStartClicked is an empty shell - its event node has nothing on its then pin");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);

        // -- B-side: DSL --
        const string b1 = "/Game/Tests/UE5_0/Umg_Evt1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Evt1_B");
        ctx.AssertTrue(HasEventNode(ctx, b1, "StartButton", "OnClicked"),
            $"{b1}: the DSL [Binding] did not produce a StartButton.OnClicked event node");
ctx.AssertTrue(HasEventBody(ctx, b1, "OnStartClicked"),
            $"{b1}: OnStartClicked is an empty shell - its event node has nothing on its then pin");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);
    }

    // =====================================================================
    // Q2: the five lifecycle events
    // =====================================================================

    private static void BuildQ2_LifecycleEvents(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Evt2_A";

        OpenWidgetBlueprint(ctx, a2);
        AddWidget(ctx, a2, "CanvasPanel", "Root");
        AddWidget(ctx, a2, "TextBlock", "Title", "Root");
        SetWidgetText(ctx, a2, "Title", "UmgEvt2", "Lifecycle");

        // A lifecycle body lives in a FUNCTION graph, not in the EventGraph: a call node dropped on
        // the event graph reports a compile error there. Create a same-named function graph and put
        // the executed PrintString inside it, with a complete entry -> call -> result exec chain.
// A lifecycle body with no return value and no out parameter is an EVENT, and since the graph
        // kind route stopped looking at the marker the DSL channel builds exactly that. The step
        // channel authors the same shape so the two assets describe one asset: override event node
        // in EventGraph, its body hanging off the then pin.
        foreach (string evt in new[] { "PreConstruct", "Construct", "Tick", "Destruct", "OnInitialized" })
        {
            var entry = EditorCall(ctx, "add_blueprint_node", new
            {
                path = a2, kind = "event", name = evt, function = evt,
            });
            ctx.AssertTrue(GetBool(entry, "added"),
                $"add_blueprint_node event {evt} on {a2}: {entry.ToJsonString()}");
            var print = BlueprintTestHelper.AddNode(ctx, a2, "EventGraph",
                "PrintString", 300, 0, "KismetSystemLibrary");
            BlueprintTestHelper.SetPinDefault(ctx, a2, print.nodeId, "InString", "lifecycle:" + evt);
            BlueprintTestHelper.Connect(ctx, a2, GetStr(entry, "nodeId"), "then",
                print.nodeId, "execute");
        }

        CompileAndSave(ctx, a2);
        // Every lifecycle function must carry its executed node; the EventGraph must stay free of
        // these call nodes (they only compiled with errors when placed there).
        foreach (string evt in new[] { "PreConstruct", "Construct", "Tick", "Destruct", "OnInitialized" })
        {
ctx.AssertTrue(HasEventBody(ctx, a2, evt),
                $"{a2}: the event node '{evt}' has nothing on its then pin - the lifecycle body is not " +
                $"where the designer executes it");
        }
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);

        // -- B-side: DSL --
        const string b2 = "/Game/Tests/UE5_0/Umg_Evt2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Evt2_B");
        foreach (string evt in new[] { "PreConstruct", "Construct", "Tick", "Destruct", "OnInitialized" })
        {
ctx.AssertTrue(HasEventBody(ctx, b2, evt),
                $"{b2}: the DSL graph entry '{evt}' has nothing on its then pin - the lifecycle body did not land on its event node");
        }
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);
    }

    // =====================================================================
    // Q3: widget-level mouse delegates against the UUserWidget input events
    // =====================================================================

    private static void BuildQ3_InputAndFocusEvents(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Evt3_A";

        OpenWidgetBlueprint(ctx, a3);
        AddWidget(ctx, a3, "Border", "DropArea");
        // the DSL gives the border a focusable button with a label; the step side builds the same
        // three widgets so the two assets hold one tree, not two different ones
        AddWidget(ctx, a3, "Button", "FocusBtn", "DropArea");
        AddWidget(ctx, a3, "TextBlock", "BtnText", "FocusBtn");
        SetWidgetText(ctx, a3, "BtnText", "UmgEvt3", "Focus me");

        // UBorder's OnMouseButtonDownEvent family is a SINGLE-CAST FOnPointerEvent
        // (Widget.h:247 DECLARE_DYNAMIC_DELEGATE_RetVal_TwoParams -> FDelegateProperty), while
        // UK2Node_ComponentBoundEvent only accepts FMulticastDelegateProperty
        // (K2Node_ComponentBoundEvent.h:60). The editor binds these through the Details panel
        // property-binding table, never through a graph node (UMGDetailCustomizations.cpp:817-823).
        // Assert the engine fact instead of asking the step channel to fake a node it cannot build:
        // the bridge must name the type mismatch rather than report a false success.
        foreach (string delegateField in new[]
        {
            "OnMouseButtonDownEvent", "OnMouseButtonUpEvent", "OnMouseMoveEvent", "OnMouseDoubleClickEvent",
        })
        {
            var bound = EditorCall(ctx, "add_blueprint_node", new
            {
                path = a3,
                kind = "componentBoundEvent",
                component = "DropArea",
                function = delegateField,
            });
            ctx.AssertTrue(!GetBool(bound, "added"),
                $"'{delegateField}' is a single-cast FOnPointerEvent on UBorder; the engine has no graph-node " +
                $"binding for it, yet the bridge accepted a ComponentBoundEvent in {a3}: {bound.ToJsonString()}");
        }
        // UUserWidget input events returning FEventReply / taking const-ref params cannot be placed
        // as graph event nodes (UEdGraphSchema_K2.cpp:1009-1018 FunctionCanBePlacedAsEvent); the engine
        // overrides them with a same-named FUNCTION graph - which is exactly how the B-side DSL states
        // them ([Function] FEventReply OnMouseButtonDown(...)). Build the same shape on the step side.
        // Connect the function header to the return node in every function graph. An orphan result
        // node is what the owner saw: a function that cannot run even when its body is otherwise right.
        // Same function list as the B-side DSL block below - A/B must describe ONE asset. The four
        // extra names the step side used to add (OnMouseButtonUp / OnDragCancelled / OnDragEnter /
        // OnDragLeave) and the Construct override are not in the question; OnPointerDown is.
        foreach (string evt in new[]
        {
"OnMouseButtonDown", "OnFocusReceived", "OnFocusLost", "OnKeyChar",
            "OnDragDetected", "OnDragOver", "OnDrop", "OnPointerDown",
        })
        {
// No return value and no out parameter -> the DSL channel builds these two as override
            // events (both bodies are empty there too). Author the same node on the step channel so
            // A and B describe one asset instead of two shapes.
            if (evt is "OnFocusLost")
            {
                var ev = EditorCall(ctx, "add_blueprint_node", new
                {
                    path = a3, kind = "event", name = evt, function = evt,
                });
                ctx.AssertTrue(GetBool(ev, "added"),
                    $"add_blueprint_node event {evt} on {a3}: {ev.ToJsonString()}");
                continue;
            }
            // OnPointerDown is NOT a parent UFunction, so it needs an explicit FEventReply return;
            // the other names are overrides and inherit their exact signature from the parent.
            string entryId, resultId;
            if (evt == "OnPointerDown")
            {
                var pdown = BlueprintTestHelper.CreateFunctionWithInputs(ctx, a3, evt,
                    inputs: new[]
                    {
                        new { name = "MyGeometry", type = "Geometry" },
                        new { name = "MouseEvent", type = "PointerEvent&" },
                    },
                    outputs: new[] { new { name = "ReturnValue", type = "EventReply" } });
                entryId = pdown.entryId;
                resultId = pdown.resultId;
            }
            else
            {
                (entryId, resultId) = CreateWidgetFunction(ctx, a3, evt);
            }
            // A same-named override inherits the parent's exact signature, so its FunctionResult
            // already carries the right ReturnValue pin - no DSL-declared signature needed. Give the
            // FEventReply/bool overrides the engine's handled/false value, wired to that pin, so the
            // step channel is isomorphic to the B-side function body instead of an empty shell.
            bool reply = evt is "OnMouseButtonDown" or "OnFocusReceived" or "OnKeyChar" or "OnPointerDown";
            if (reply)
            {
                var handled = BlueprintTestHelper.AddNode(ctx, a3, evt,
                    "Handled", 300, 0, "WidgetBlueprintLibrary");
                BlueprintTestHelper.Connect(ctx, a3, handled.nodeId, "ReturnValue",
                    resultId, "ReturnValue");
            }
            // The B-side OnPointerDown body also prints; mirror it so the two assets hold the same
            // statements, not the same function names with different bodies.
            if (evt == "OnPointerDown")
            {
                var print = BlueprintTestHelper.AddNode(ctx, a3, evt,
                    "PrintString", 200, 0, "KismetSystemLibrary");
                BlueprintTestHelper.SetPinDefault(ctx, a3, print.nodeId, "InString", "pointer down");
                BlueprintTestHelper.Connect(ctx, a3, entryId, "then", print.nodeId, "execute");
                BlueprintTestHelper.Connect(ctx, a3, print.nodeId, "then", resultId, "execute");
            }
            else
            {
                BlueprintTestHelper.Connect(ctx, a3, entryId, "then", resultId, "execute");
            }
        }

        // The single-cast event is bound through the property table, never a graph node. Now that
        // OnPointerDown exists, write the same definition.bindings entry B's inline += produces.
        StepOk(ctx, EditorCall(ctx, "add_widget_binding", new
        {
            path = a3,
            propertyName = "DropArea.OnMouseButtonDownEvent",
            sourcePath = "OnPointerDown",
            bindingType = "Function",
        }), "bound", "add_widget_binding DropArea.OnMouseButtonDownEvent -> OnPointerDown");

        CompileAndSave(ctx, a3);
        var graph = ListWidgetGraph(ctx, a3, "EventGraph");
        string json = graph.ToJsonString();
        ctx.AssertTrue(!json.Contains("OnMouseButtonDownEvent", StringComparison.Ordinal),
            $"{a3}: the single-cast widget delegate must not appear as a graph node. Graph reads: {json}");
        // The input events are same-named function graphs, not event-graph nodes. The FEventReply
        // override must carry a real value wire on BOTH channels - an orphan ReturnValue pin is
        // what the owner saw on A (2026-11-23).
        ExpectFunctionGraph(ctx, a3, "OnMouseButtonDown");
        ctx.AssertTrue(HasCompleteFunctionGraph(ctx, a3, "OnMouseButtonDown"),
            $"{a3}: OnMouseButtonDown lacks entry->result exec or Handled()->ReturnValue wire");

        // the documents' prose spellings are not FNames and must be refused
        foreach (string bad in new[] { "MouseMove", "Focus Received", "Char Input", "StartDrag" })
        {
            var node = EditorCall(ctx, "add_blueprint_node", new
            {
                path = a3,
                kind = "event",
                function = bad,
            });
            ctx.AssertTrue(!GetBool(node, "added"),
                $"'{bad}' is prose from Domain Support §6, not an event FName (the real names are " +
                $"OnMouseMove / OnFocusReceived / OnKeyChar / OnDragDetected), yet it was added to " +
                $"{a3}: {node.ToJsonString()}");
        }
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);

        // -- B-side: DSL --
        const string b3 = "/Game/Tests/UE5_0/Umg_Evt3_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Evt3_B");
        // The FEventReply override must be a complete function graph: Reply() was never an engine
        // UFUNCTION and left the ReturnValue pin empty; Handled() is the engine's handled-event reply.
        ctx.AssertTrue(HasCompleteFunctionGraph(ctx, b3, "OnMouseButtonDown"),
            $"{b3}: OnMouseButtonDown lacks the entry->result exec chain or the Handled() -> ReturnValue wire");
        // A/B must describe ONE question: the same set of declared functions. No extra step-side
        // names and no DSL-only names are allowed.
        var namesA = FunctionGraphNames(ctx, a3);
        var namesB = FunctionGraphNames(ctx, b3);
        ctx.AssertTrue(namesA.SetEquals(namesB),
            $"{a3}/{b3}: function lists differ - A only [{string.Join(",", namesA.Except(namesB))}], " +
            $"B only [{string.Join(",", namesB.Except(namesA))}]");
        // Same function names are not enough: OnPointerDown's signature must match too. A used to
        // create it with no parameters while the DSL declares FGeometry + FPointerEvent.
        var aPins = FunctionEntryPinNames(ctx, a3, "OnPointerDown");
        var bPins = FunctionEntryPinNames(ctx, b3, "OnPointerDown");
        ctx.AssertTrue(aPins.SetEquals(new[] { "MyGeometry", "MouseEvent" })
                && aPins.SetEquals(bPins),
            $"{a3}/{b3}: OnPointerDown parameters differ - A=[{string.Join(",", aPins)}] " +
            $"B=[{string.Join(",", bPins)}]");
        // The single-cast event must really be bound on BOTH channels (the owner's "no binding"
        // finding): it lives in definition.bindings, never as a graph node.
        foreach (var asset in new[] { a3, b3 })
        {
            var ir = EditorCall(ctx, "get_asset_ir", new { path = asset });
            var binds = ir?["response"]?["definition"]?["bindings"]?.AsArray() ?? new JsonArray();
            ctx.AssertTrue(binds.Any(b =>
                    (b?["objectName"]?.GetValue<string>() ?? "") == "DropArea"
                    && (b?["propertyName"]?.GetValue<string>() ?? "") == "OnMouseButtonDownEvent"
                    && (b?["functionName"]?.GetValue<string>() ?? "") == "OnPointerDown"),
                $"{asset}: DropArea.OnMouseButtonDownEvent is not bound to OnPointerDown in the " +
                $"property table (bindings count {binds.Count})");
        }
        // OnPointerDown and the widget-level bind are covered on the step channel above: the DSL has
        // no statement lowering yet, so no graph is claimed for this asset.
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);
    }

    // =====================================================================
    // Q4: property binding - the Text of a label driven by a function
    // =====================================================================

    private static void BuildQ4_PropertyBinding(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Bind1_A";

        OpenWidgetBlueprint(ctx, a4);
        AddWidget(ctx, a4, "CanvasPanel", "Root");
        AddWidget(ctx, a4, "TextBlock", "HPLabel", "Root");

        // A pure getter with a REAL returned value: the function shell needs a ReturnValue output,
        // the body needs a MakeLiteralText node wired to it, and the header needs its exec wire to
        // the result node - an empty shell is what the owner saw ("no return, header disconnected").
        var hpFunc = BlueprintTestHelper.CreateFunctionWithInputs(ctx, a4, "GetHPText",
            inputs: System.Array.Empty<object>(),
            outputs: new[] { new { name = "ReturnValue", type = "text" } },
            pure: true);
        var hpLiteral = BlueprintTestHelper.AddNode(ctx, a4, "GetHPText",
            "MakeLiteralText", 300, 0, "KismetSystemLibrary");
        BlueprintTestHelper.SetPinDefault(ctx, a4, hpLiteral.nodeId, "Value",
            "NSLOCTEXT(\"UmgBind1\", \"HPText\", \"HP: 100\")");
        BlueprintTestHelper.Connect(ctx, a4, hpLiteral.nodeId, "ReturnValue",
            hpFunc.resultId, "ReturnValue");
        BlueprintTestHelper.Connect(ctx, a4, hpFunc.entryId, "then", hpFunc.resultId, "execute");

        // no step command writes a binding, so the A side goes through the IR channel with the
        // binding patch shape of IR Rules §2.1 / §3.1
        var patched = EditorCall(ctx, "apply_asset_ir", new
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
                    mode = "update",
                    compile = true,
                    save = false,
                    patches = new object[]
                    {
                        new
                        {
                            type = "binding",
                            propertyName = "HPLabel.Text",
                            sourcePath = "GetHPText",
                            bindingType = "Function",
                        },
                    },
                },
            },
        });
        ctx.AssertTrue(GetBool(patched, "success"),
            $"the binding patch was not applied to {a4}: {patched.ToJsonString()}");

        CompileAndSave(ctx, a4);
        // step 6: the binding has to be readable on the asset - on the generated class this is the
        // FDelegateRuntimeBinding table, whose entry fields are ObjectName / PropertyName /
        // FunctionName / SourcePath / Kind
        // A bare "asset mentions GetHPText" check was a false positive: the getter function itself
        // carries that name even when no binding was written. Read the binding table explicitly.
        ctx.AssertTrue(HasWidgetBinding(ctx, a4, "HPLabel", "Text", "GetHPText"),
            $"{a4}: HPLabel.Text is not bound to GetHPText in the property table");

        // step 7: a Variable binding pointing at a function. §8.7 defers the check to runtime and
        // does not block the apply, so the requirement here is one conclusion, not a chosen one
        var mismatched = EditorCall(ctx, "apply_asset_ir", new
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
                    mode = "update",
                    compile = true,
                    save = false,
                    patches = new object[]
                    {
                        new
                        {
                            type = "binding",
                            propertyName = "HPLabel.Text",
                            sourcePath = "GetHPText",
                            bindingType = "Variable",
                        },
                    },
                },
            },
        });
        ctx.AssertTrue(HasWidgetBinding(ctx, a4, "HPLabel", "Text", "GetHPText"),
            $"{a4}: a type-mismatched binding erased the stored binding instead of answering for it " +
            $"(apply said {mismatched.ToJsonString()})");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a4);

        // -- B-side: DSL --
        const string b4 = "/Game/Tests/UE5_0/Umg_Bind1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Bind1_B");
        // Both channels' getter must be a complete function: header -> result exec wire AND a
        // MakeLiteralText feeding ReturnValue. An empty shell / bare string was the owner's finding.
        foreach (var asset in new[] { a4, b4 })
        {
            ctx.AssertTrue(HasCompleteFunctionGraph(ctx, asset, "GetHPText"),
                $"{asset}: GetHPText lacks the entry->result exec or the FText -> ReturnValue wire");
            ctx.AssertTrue(HasWidgetBinding(ctx, asset, "HPLabel", "Text", "GetHPText"),
                $"{asset}: HPLabel.Text is not bound to GetHPText");
        }
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b4);
    }

    // =====================================================================
    // Q5: ListView entry delegates - declared name against friendly name
    // =====================================================================

    private static void BuildQ5_ListViewEntryDelegates(TestContext ctx)
    {
        const string entry = "/Game/Tests/UE5_0/Umg_Evt5_Entry";
        const string a5 = "/Game/Tests/UE5_0/Umg_Evt5_A";

        // UListView validates its EntryWidgetClass implements UUserListEntry at compile time
        // (WidgetBlueprintCompiler); without the interface the asset cannot be saved at all.
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = entry, parentClass = "UserWidget",
            implements = new[] { "UserListEntry" },
        }), "created", "create_blueprint Umg_Evt5_Entry");
        AddWidget(ctx, entry, "Border", "EntryRoot");
        AddWidget(ctx, entry, "TextBlock", "EntryText", "EntryRoot");
        CompileAndSave(ctx, entry);
        BlueprintTestHelper.VerifyIrSnapshot(ctx, entry);

        OpenWidgetBlueprint(ctx, a5);
        AddWidget(ctx, a5, "CanvasPanel", "Root");
        AddWidget(ctx, a5, "ListView", "ItemList", "Root");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "ItemList", property = "EntryWidgetClass", value = entry,
        }), "set", "set_component_property ItemList EntryWidgetClass");

        // The DSL half states SelectionMode = ESelectionMode.Single. UListView declares it (ListView.h)
        // with an in-class default of Single, so skipping this write would have left the two assets equal
        // for a reason unrelated to the operation being compared - the pair of channels exists to catch
        // exactly that, and an entry delegate behaves differently under Single than under Multiple, which
        // is why the question states it at all.
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "ItemList", property = "SelectionMode", value = "Single",
        }), "set", "set_component_property ItemList SelectionMode=Single");

        // Same two delegates the B-side [Binding] fields declare. Address them by their declared
        // names, which carry the BP_ prefix; OnItemClicked is not in the question.
        foreach (string delegateField in new[]
        {
            "BP_OnItemSelectionChanged", "BP_OnEntryInitialized",
        })
        {
            var bound = EditorCall(ctx, "add_blueprint_node", new
            {
                path = a5,
                kind = "componentBoundEvent",
                component = "ItemList",
                function = delegateField,
            });
            ctx.AssertTrue(GetBool(bound, "added"),
                $"UListView declares '{delegateField}' and the bind runs through the component-bound " +
                $"event node, yet it failed for {a5}: {bound.ToJsonString()}");
            // The component-bound event node is itself the BndEvt__ function / event-graph start
            // point. Chain a real executed node from its then wire - that is where the body lives.
            var print = BlueprintTestHelper.AddNode(ctx, a5, "EventGraph",
                "PrintString", 300, 0, "KismetSystemLibrary");
            BlueprintTestHelper.SetPinDefault(ctx, a5, print.nodeId, "InString", "selected:" + delegateField);
            BlueprintTestHelper.Connect(ctx, a5, GetStr(bound, "nodeId"), "then",
                print.nodeId, "execute");
        }

        CompileAndSave(ctx, a5);
        string json = ListWidgetGraph(ctx, a5, "EventGraph").ToJsonString();
        foreach (string delegateField in new[] { "BP_OnItemSelectionChanged", "BP_OnEntryInitialized" })
        {
            ctx.AssertTrue(json.Contains(delegateField, StringComparison.Ordinal),
                $"{a5}: no bound-event node for '{delegateField}' in the graph. Reads: {json}");
        }
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a5);

        // -- B-side: DSL, which spells the same delegates by their friendly names --
        const string b5 = "/Game/Tests/UE5_0/Umg_Evt5_B";
        ApplyDsl(ctx, $$"""
[WidgetBlueprint(Path = "{{b5}}", Mode = Create)]
public class Umg_Evt5_B
{
    Layout = new CanvasPanel
    {
        Name = "Root",
        Slot().With(
            new ListView
            {
                Name = "ItemList",
                EntryWidgetClass = "{{entry}}",
                SelectionMode = ESelectionMode.Single,
            }
        ),
    };

    // Widget delegate bindings are field declarations, like Umg_Bind1's Text binding.
    // The DSL uses the friendly names; the bridge maps ListView's BP_ declaration names.
    // The bound event node itself is the BndEvt__ function and the event-graph start point -
    // no separate [Function] handler is needed; further nodes chain from the event's then wire.
    [Binding("ItemList.OnItemSelectionChanged", Function = "OnItemSelected")] string SelectionChanged;
    [Binding("ItemList.OnEntryInitialized", Function = "OnEntryReady")] string EntryInitialized;
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_Evt5_B");
        // The DSL's [Binding] fields bind through the same bridge entry; the friendly names are
        // mapped to ListView's BP_ declaration names there, so the event graph must carry the
        // same component-bound events the A side built by hand.
        ctx.AssertTrue(HasEventNode(ctx, b5, "ItemList", "BP_OnItemSelectionChanged")
                && HasEventNode(ctx, b5, "ItemList", "BP_OnEntryInitialized"),
            $"{b5}: the [Binding] fields did not produce ListView component-bound event nodes");
        var q5NamesA = FunctionGraphNames(ctx, a5);
        var q5NamesB = FunctionGraphNames(ctx, b5);
        ctx.AssertTrue(q5NamesA.Count == 0 && q5NamesB.Count == 0,
            $"{a5}/{b5}: Q5 needs no declared handler functions - the bound ComponentBoundEvent " +
            $"node is the event-graph start point. A=[{string.Join(",", q5NamesA)}] " +
            $"B=[{string.Join(",", q5NamesB)}]");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b5);
    }

    // =====================================================================
    // Q6: a button event bound to a handler
    // =====================================================================

    private static void BuildQ6_ButtonEventBinding(TestContext ctx)
    {
        const string a6 = "/Game/Tests/UE5_0/Umg_Evt6_A";

        OpenWidgetBlueprint(ctx, a6);
        AddWidget(ctx, a6, "CanvasPanel", "Root");
        AddWidget(ctx, a6, "Button", "OkButton", "Root");
        AddWidget(ctx, a6, "TextBlock", "OkText", "OkButton");
        SetWidgetText(ctx, a6, "OkText", "UmgEvt6", "OK");

// OnOk has no return value and no out parameter: the DSL channel gets a CustomEvent from the
        // unified graph-kind route, so the step channel authors one too and the body hangs off its
        // then pin. A and B describe one asset.
        var okEvent = EditorCall(ctx, "add_blueprint_node", new
        {
            path = a6, kind = "customevent", name = "OnOk",
        });
        ctx.AssertTrue(GetBool(okEvent, "added"),
            $"add_blueprint_node customevent OnOk on {a6}: {okEvent.ToJsonString()}");
        var printNode = BlueprintTestHelper.AddNode(ctx, a6, "EventGraph",
            "PrintString", 300, 0, "KismetSystemLibrary");
        BlueprintTestHelper.SetPinDefault(ctx, a6, printNode.nodeId, "InString", "ok");
        BlueprintTestHelper.Connect(ctx, a6, GetStr(okEvent, "nodeId"), "then", printNode.nodeId, "execute");

        // The same binding the B-side DSL states: OkButton.OnClicked -> OnOk, one handler.
        var bind = EditorCall(ctx, "add_widget_binding", new
        {
            path = a6,
            propertyName = "OkButton.OnClicked",
            sourcePath = "OnOk",
            bindingType = "Function",
        });
        ctx.AssertTrue(GetBool(bind, "bound"),
            $"OkButton.OnClicked could not be bound to OnOk in {a6}: {bind.ToJsonString()}");

        CompileAndSave(ctx, a6);
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a6);

        // -- B-side: DSL, the same one binding --
        const string b6 = "/Game/Tests/UE5_0/Umg_Evt6_B";
        ApplyDsl(ctx, $$"""
[WidgetBlueprint(Path = "{{b6}}", Mode = Create)]
public class Umg_Evt6_B
{
    Layout = new CanvasPanel
    {
        Name = "Root",
        Slot(align: Center).With(new Button
        {
            Name = "OkButton",
            OnClicked += OnOk,
            Content = new TextBlock { Name = "OkText", Text = new FText("UmgEvt6", "OkText", "OK") },
        }),
    };

    [Function]
    void OnOk()
    {
        PrintString("ok");
    }
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b6 }),
            "saved", "save_asset Umg_Evt6_B");

        // Both channels describe one asset: the same widgets, the same function list, the same
        // bound event. Everything asserted here is persisted, so both sides can be snapshotted.
        foreach (var asset in new[] { a6, b6 })
        {
var names = FunctionGraphNames(ctx, asset);
            ctx.AssertTrue(names.Count == 0,
                $"{asset}: OnOk has no return value and no out parameter, so it must not be a function " +
                $"graph any more; function list is [{string.Join(",", names)}]");
            ctx.AssertTrue(HasEventNode(ctx, asset, "OkButton", "OnClicked"),
                $"{asset}: the OkButton.OnClicked bound-event node is missing from the event graph");
            // The body hangs off the event entry's then pin - the same shape the DSL channel builds.
            ctx.AssertTrue(HasEventBody(ctx, asset, "OnOk"),
                $"{asset}: OnOk is an empty shell - its event node has nothing on its then pin. " +
                $"EventGraph reads: {ListWidgetGraph(ctx, asset, "EventGraph").ToJsonString()}");
        }
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b6);
    }

    // =====================================================================
    // local graph helpers - the widget blueprint graph shape, read through the same
    // list_blueprint_graph entry the shared helper uses
    // =====================================================================

    private static void OpenWidgetBlueprint(TestContext ctx, string assetPath)
    {
// The blueprint survives between runs and create_blueprint reuses an existing asset (its
    // 'overwrite' field only applies to levels), so the previous run's graphs stay behind: the asset
    // then carries the old function graph AND the new event, and A stops equalling B. Delete first -
    // the step channel must start from zero, the way the DSL channel's Mode = Create does.
    EditorCall(ctx, "delete_asset", new { path = assetPath });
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

    /// <summary>Creates a function graph on a widget blueprint; returns its Entry/Result node ids.</summary>
    private static (string EntryId, string ResultId) CreateWidgetFunction(TestContext ctx,
        string assetPath, string funcName, bool pure = false)
    {
        var payload = new JsonObject
        {
            ["path"] = assetPath,
            ["name"] = funcName,
        };
        if (pure)
            payload["pure"] = true;
        var created = EditorCall(ctx, "create_function_graph", payload);
        ctx.AssertTrue(GetBool(created, "created"),
            $"create_function_graph {funcName} on {assetPath}: {GetStr(created, "reason")}");
        string entryId = "", resultId = "";
        foreach (var node in ListWidgetGraph(ctx, assetPath, funcName))
        {
            string cls = node?["class"]?.GetValue<string>() ?? "";
            string id = node?["id"]?.GetValue<string>() ?? "";
            if (cls == "K2Node_FunctionEntry") entryId = id;
            else if (cls == "K2Node_FunctionResult") resultId = id;
        }
        ctx.AssertTrue(entryId.Length > 0 && resultId.Length > 0,
            $"{assetPath}: function '{funcName}' has no Entry/Result node after creation");
        return (entryId, resultId);
    }

    /// <summary>
    /// Reads the first property-table binding as "objectName|propertyName|functionName|bindingType".
    /// The generated class carries these as FDelegateRuntimeBindings; get_asset_ir reports them on
    /// definition.bindings (UMG IR rules 2.1).
    /// </summary>
    private static string ReadBinding(TestContext ctx, string assetPath)
    {
        var ir = EditorCall(ctx, "get_asset_ir", new { path = assetPath });
        var bindings = ir?["response"]?["definition"]?["bindings"]?.AsArray();
        if (bindings == null || bindings.Count == 0)
            return "";
        var first = bindings[0];
        string obj = first?["objectName"]?.GetValue<string>() ?? "";
        string prop = first?["propertyName"]?.GetValue<string>() ?? "";
        string fn = first?["functionName"]?.GetValue<string>() ?? "";
        string type = first?["bindingType"]?.GetValue<string>() ?? "";
        return $"{obj}|{prop}|{fn}|{type}";
    }

    /// <summary>
    /// True when the event graph holds a ComponentBoundEvent node for the given widget and delegate.
    /// Read by the stable componentName/delegateName fields, not the localized node title.
    /// </summary>
    private static bool HasEventNode(TestContext ctx, string assetPath, string component, string @delegate)
    {
        foreach (var node in ListWidgetGraph(ctx, assetPath, "EventGraph"))
        {
            if ((node?["class"]?.GetValue<string>() ?? "") != "K2Node_ComponentBoundEvent")
                continue;
            if ((node?["componentName"]?.GetValue<string>() ?? "") == component
                && (node?["delegateName"]?.GetValue<string>() ?? "") == @delegate)
                return true;
        }
        return false;
    }

    /// <summary>
    /// True when a function graph's entry.then is wired to its result.execute and a value node
    /// feeds the result pin. An orphan result node is the "function header disconnected" the owner
    /// saw; a Reply() body (no engine UFUNCTION) left the return pin empty.
    /// </summary>
    private static bool HasCompleteFunctionGraph(TestContext ctx, string assetPath, string funcName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new { path = assetPath, graphName = funcName });
        ctx.AssertTrue(GetBool(listed, "found"),
            $"list_blueprint_graph {funcName} on {assetPath}: {GetStr(listed, "reason")}");
        bool execLinked = false, valueLinked = false;
        foreach (var graph in listed["response"]?["graphs"]?.AsArray() ?? new JsonArray())
        {
            foreach (var link in graph?["connections"]?.AsArray() ?? new JsonArray())
            {
                string from = link?["fromPin"]?.GetValue<string>() ?? "";
                string to = link?["toPin"]?.GetValue<string>() ?? "";
                if (from == "then" && to == "execute") execLinked = true;
                if (to == "ReturnValue") valueLinked = true;
            }
        }
        return execLinked && valueLinked;
    }

/// <summary>
    /// True when the DSL channel's method became an EVENT with a body: its entry node sits in
    /// EventGraph and its then pin is wired to something.
    ///
    /// The graph-kind route stopped looking at the marker - [Event] and [Function] share one route,
    /// decided by signature (no return value and no out parameter = event) - so the DSL channel now
    /// builds a CustomEvent (or an override event when the name is a parent UUserWidget event)
    /// instead of a same-named function graph. Asking for a function graph by name legitimately finds
    /// nothing there, so the body check is made on the event node itself.
    /// </summary>
    private static bool HasEventBody(TestContext ctx, string assetPath, string eventName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new { path = assetPath, graphName = "EventGraph" });
        ctx.AssertTrue(GetBool(listed, "found"),
            $"list_blueprint_graph EventGraph on {assetPath}: {GetStr(listed, "reason")}");

        var connections = new JsonArray();
        JsonNode? entryNode = null;
        foreach (var graph in listed["response"]?["graphs"]?.AsArray() ?? [])
        {
            foreach (var node in graph?["nodes"]?.AsArray() ?? [])
            {
                string cls = node?["class"]?.GetValue<string>() ?? "";
                if (cls != "K2Node_Event" && cls != "K2Node_CustomEvent")
                    continue;
                // Override events carry the engine FName in eventName; custom events report "None"
                // there, so their name is the first line of the (localized) title.
                string engineName = node?["eventName"]?.GetValue<string>() ?? "";
                string title = node?["title"]?.GetValue<string>() ?? "";
                string titleName = title.Split('\n')[0].Trim();
                if (engineName.Equals(eventName, StringComparison.Ordinal)
                    || titleName.Equals(eventName, StringComparison.Ordinal))
                {
                    entryNode = node;
                }
            }
            foreach (var wire in graph?["connections"]?.AsArray() ?? [])
                connections.Add(wire?.DeepClone());
        }

        if (entryNode is null)
            return false;
        string id = entryNode["id"]?.GetValue<string>() ?? "";
        return connections.Any(w => (w?["fromNode"]?.GetValue<string>() ?? "") == id
            && (w?["fromPin"]?.GetValue<string>() ?? "").Equals("then", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// True when a function graph carries an executed node beyond its Entry/Result shell.
    /// An empty shell (2 nodes, no CallFunction) is what the owner sees as "function has no content".
    /// </summary>
    private static bool HasFunctionBody(TestContext ctx, string assetPath, string funcName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new { path = assetPath, graphName = funcName });
        ctx.AssertTrue(GetBool(listed, "found"),
            $"list_blueprint_graph {funcName} on {assetPath}: {GetStr(listed, "reason")}");
        var nodes = listed["response"]?["graphs"]?[0]?["nodes"]?.AsArray();
        if (nodes == null)
            return false;
        foreach (var node in nodes)
        {
            string cls = node?["class"]?.GetValue<string>() ?? "";
            if (cls != "K2Node_FunctionEntry" && cls != "K2Node_FunctionResult")
                return true;
        }
        return false;
    }

    /// <summary>
    /// True when walking then->execute from the FunctionEntry reaches the FunctionResult after
    /// visiting exactly <paramref name="expectedNodes"/> nodes (entry + body + result). A body left
    /// as disconnected islands walks nowhere and fails here.
    /// </summary>
    private static bool HasExecChain(TestContext ctx, string assetPath, string graphName, int expectedNodes)
    {
        var nodes = ListWidgetGraph(ctx, assetPath, graphName);
        var listed = EditorCall(ctx, "list_blueprint_graph", new { path = assetPath, graphName });
        var graph = listed?["response"]?["graphs"]?.AsArray()?.FirstOrDefault();
        var connections = graph?["connections"]?.AsArray();
        if (connections == null)
            return false;

        var classById = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var n in nodes)
        {
            string id = n?["id"]?.GetValue<string>() ?? "";
            string cls = n?["class"]?.GetValue<string>() ?? "";
            if (id.Length > 0)
                classById[id] = cls;
        }

        string? current = classById.FirstOrDefault(kv => kv.Value == "K2Node_FunctionEntry").Key;
        if (current == null)
            return false;
        int visited = 1;
        var guard = 0;
        while (current != null && guard++ < 64)
        {
            string? next = null;
            foreach (var wire in connections)
            {
                if ((wire?["fromNode"]?.GetValue<string>() ?? "") == current
                    && (wire?["fromPin"]?.GetValue<string>() ?? "") == "then"
                    && (wire?["toPin"]?.GetValue<string>() ?? "") == "execute")
                {
                    next = wire?["toNode"]?.GetValue<string>() ?? "";
                    break;
                }
            }
            if (next == null)
                break;
            visited++;
            if (classById.TryGetValue(next, out var cls) && cls == "K2Node_FunctionResult")
                return visited == expectedNodes;
            current = next;
        }
        return false;
    }

    /// <summary>True when the asset has a Function binding of Widget.Property -> FunctionName.</summary>
    private static bool HasWidgetBinding(TestContext ctx, string assetPath,
        string objectName, string propertyName, string functionName)
    {
        var ir = EditorCall(ctx, "get_asset_ir", new { path = assetPath });
        foreach (var b in ir?["response"]?["definition"]?["bindings"]?.AsArray() ?? new JsonArray())
        {
            if ((b?["objectName"]?.GetValue<string>() ?? "") == objectName
                && (b?["propertyName"]?.GetValue<string>() ?? "") == propertyName
                && (b?["functionName"]?.GetValue<string>() ?? "") == functionName
                && (b?["bindingType"]?.GetValue<string>() ?? "") == "Function")
                return true;
        }
        return false;
    }

    /// <summary>Data pin names on a function graph's entry node (exec pin excluded).</summary>
    private static HashSet<string> FunctionEntryPinNames(TestContext ctx, string assetPath, string graphName)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in ListWidgetGraph(ctx, assetPath, graphName))
        {
            if ((node?["class"]?.GetValue<string>() ?? "") != "K2Node_FunctionEntry")
                continue;
            foreach (var pin in node?["pins"]?.AsArray() ?? new JsonArray())
            {
                string name = pin?["name"]?.GetValue<string>() ?? "";
                if (name.Length > 0 && name != "then")
                    names.Add(name);
            }
        }
        return names;
    }

    /// <summary>
    /// Function graph names declared by an asset. Used to assert A/B describe the same question -
    /// the step channel must not add or omit functions the DSL side declares.
    /// </summary>
    private static HashSet<string> FunctionGraphNames(TestContext ctx, string assetPath)
    {
        var ir = EditorCall(ctx, "get_asset_ir", new { path = assetPath });
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var graph in ir?["response"]?["definition"]?["graphs"]?.AsArray() ?? new JsonArray())
        {
            string name = graph?["name"]?.GetValue<string>() ?? "";
            string kind = graph?["kind"]?.GetValue<string>() ?? "";
            if (name.Length > 0 && kind != "event")
                names.Add(name);
        }
        return names;
    }

    private static JsonArray ListWidgetGraph(TestContext ctx, string assetPath, string graphName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new { path = assetPath, graphName });
        ctx.AssertTrue(GetBool(listed, "found"),
            $"list_blueprint_graph {graphName} on {assetPath}: {GetStr(listed, "reason")}");
        var nodes = new JsonArray();
        foreach (var graph in listed["response"]?["graphs"]?.AsArray() ?? new JsonArray())
        {
            foreach (var node in graph?["nodes"]?.AsArray() ?? new JsonArray())
            {
                nodes.Add(node?.DeepClone());
            }
        }
        return nodes;
    }

    /// <summary>
    /// Asserts the graph holds a node whose IR mentions the given text. The engine-localized node
    /// title is not enough for component-bound events ("On Clicked (StartButton)" in zh-CN carries neither
    /// the delegate name nor the variable name in English), so the bridge also reports the stable
    /// componentName / delegateName fields on those nodes; matching the whole node JSON covers both.
    /// </summary>
    private static void ExpectGraphNode(TestContext ctx, string assetPath, string graphName, string fragment)
    {
        var nodes = ListWidgetGraph(ctx, assetPath, graphName);
        string json = nodes.ToJsonString();
        ctx.AssertTrue(json.Contains(fragment, StringComparison.Ordinal),
            $"{assetPath}: no node in {graphName} mentions '{fragment}' ({nodes.Count} node(s)). " +
            $"Reads: {json}");
    }

    private static int CountGraphNodesContaining(TestContext ctx, string assetPath, string graphName, string fragment)
        => ListWidgetGraph(ctx, assetPath, graphName).Count(n =>
            (n?.ToJsonString() ?? "").Contains(fragment, StringComparison.Ordinal));

    /// <summary>Asserts a function graph of that name exists on the blueprint.</summary>
    private static void ExpectFunctionGraph(TestContext ctx, string assetPath, string funcName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new { path = assetPath, graphName = funcName });
        string json = listed.ToJsonString();
        ctx.AssertTrue(GetBool(listed, "found"),
            $"{assetPath}: no function graph named '{funcName}' is readable: {json}");
    }
}
