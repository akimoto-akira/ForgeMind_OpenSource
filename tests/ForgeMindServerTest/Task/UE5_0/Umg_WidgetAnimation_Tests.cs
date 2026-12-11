// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 146 - UMG Widget Animation (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - widget animation"
//             (Tasks/UE_5.0UMG/UMG-WidgetAnimation.md), reduced to what the two
//             channels can author in a single Create pass.
//
// Verification chain (spec section 6, done before writing):
//   * Engine index (ForgeMind.SpkTool overloads, engine.spk 5.0): PlayAnimation
//     (UUserWidget, UserWidget.h:920), PlayAnimationTimeRange (:949),
//     StopAnimation (:983), PauseAnimation (:1000), SetAnimationCurrentTime (:1018),
//     IsAnimationPlaying (:1027), ReverseAnimation (:1059). PauseAnimationReverse has
//     zero hits - never written (the doc already carried that ruling).
//   * Bridge facts (ForgeMindIR_UMG.cpp): a widget animation is NOT a standalone asset -
//     the create funnel for assetType=widget_animation needs a host blueprint ("host" or
//     the blueprint's own path) and answers HOST_NOT_FOUND otherwise (:1214-1256), and the
//     duration/rate land on the MovieScene playback range because UWidgetAnimation has no
//     reflectable SequenceLength in 5.0 (:1207-1209). Both doors (assetType=widget_animation
//     and the blueprint's own animations array) go through CreateAnimationInHost (:1095-1118).
//   * DSL surface (WidgetBlueprintTranslator.cs): an authored animation is a field attribute
//     with string-valued named arguments - [WidgetAnimation(Name="FadeIn", Length="1.5",
//     FrameRate="30")] collects definition.animations [{name, length, frameRate}] (:181-212,
//     :2141-2176), verified offline with ForgeMind.SpkTool translate. [WidgetAnimation(Path=..)]
//     collects definition.animationReferences instead.
//
// Rulings applied (user, 2026-11-24):
//   * Doc question 2 (tracks / sections / keyframes) is excluded: the bridge names MovieScene
//     channel authoring an open gap (ForgeMindIR_UMG.cpp:1928) and the DSL authored-animation
//     form carries no track payload.
//   * Doc questions 3 and 7 are excluded: both reach animationReference through
//     mode=update patches ([Delete] members produce delete patches), and Update/Delete do
//     not go into a case; question 6 (BindToAnimationStarted / Finished) stays out because
//     the functions carry BlueprintInternalUseOnly and the doc left that ruling open.
//   * A/B equivalence is mandatory: the B side replays all seven play-control function
//     graphs with the same wiring as the step channel - each call's Animation pin is fed
//     by a "FadeIn" variable-get (the widget compiler turns every entry of
//     UWidgetBlueprint::Animations into a same-named UWidgetAnimation* member,
//     WidgetBlueprintCompiler.cpp:498-526), and each exec call chains on into its
//     function's result node. CheckPlaying returns bool: both channels declare the
//     ReturnValue and wire call.ReturnValue -> result.ReturnValue (the NoTrailingResult
//     marker that used to silence a bool function was the flaw's B-side half).
//   * Mis-touch comparison (VerifyIrSnapshot) inserted per user instruction 2026-11-28:
//     one A-side self baseline, one B-side self baseline, and one A/B parity per question
//     (four assets, six snapshot points). Baselines persist under TestRuns/5.0/ and are
//     (re)seeded on the first run. The earlier set of baselines (Umg_Anim1_A/B,
//     Umg_Play1_A/B) was deleted on the user's order earlier the same day, before this
//     re-insertion - no stale baseline is left behind.
//   * this.FadeIn resolution (owner finding 2026-11-28, the Q2 shared A/B flaw): the shared
//     GraphCallLowering only accepted literal arguments, so the B side's this.FadeIn left
//     the Animation pin empty; the lowerer now carries a per-domain data-arg resolver and
//     the UMG domain resolves animation member names into VariableGet sources. The bridge
//     creates authored animations before the graphs and its getter branch admits a name
//     that matches a hosted animation (the property itself appears at compile time).
// =========================================================================

public sealed class Umg_WidgetAnimation : ITestCase
{
    public string Name => "UMG Widget Animation (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 146;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_AnimationLivesInItsHost(ctx);
        BuildQ2_PlayControlGraphs(ctx);

        await Task.CompletedTask;
    }

    // Q1: the A side builds its own animation step by step inside Umg_Anim1_A; the B side
    // authors the same-named animation through the [WidgetAnimation] attribute in
    // Umg_Anim1_B. The two assets are the comparison pair - no helper host is involved.
    private static void BuildQ1_AnimationLivesInItsHost(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Anim1_A";
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Anim1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "Title", parent = "Root",
        }), "added", "add_widget_child TextBlock Title");
        SetWidgetText(ctx, a1, "Title", "UmgAnim1", "Fade target");
        CompileAndSave(ctx, a1);

        // positive: the blueprint's own path hosts the animation; the A-side asset is
        // the counterpart of Umg_Anim1_B, not a helper host blueprint.
        var animation = EditorCall(ctx, "apply_asset_ir", new
        {
            assetType = "widget_animation",
            mode = "create",
            path = a1,
            definition = new
            {
                name = "FadeIn",
                length = 1.5,
                frameRate = new { numerator = 30, denominator = 1 },
            },
        });
        StepOk(ctx, animation, "success", "apply_asset_ir widget_animation FadeIn in Umg_Anim1_A");
        ctx.AssertTrue(GetStr(animation, "host").StartsWith(a1, StringComparison.Ordinal),
            $"the A-side create should report its own host: {animation.ToJsonString()}");
        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);

        // -- B-side: the authored [WidgetAnimation] attribute creates the same-named
        //    animation inside its own host blueprint --
        const string b1 = "/Game/Tests/UE5_0/Umg_Anim1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Anim1_B");
        VerifyIrSnapshot(ctx, b1);
        VerifyIrSnapshot(ctx, a1, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "Title");
        ExpectAnimationLength(ctx, a1, 1.5, 30);
        ExpectAnimationLength(ctx, b1, 1.5, 30);
    }

    // Q2: the play-control surface on the step channel - one function graph per call,
    // the two PlayAnimation scalars pinned, every node in the graph where the designer
    // executes it.
    private static void BuildQ2_PlayControlGraphs(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Play1_A";

        // The asset survives between runs and create_blueprint reuses it (its 'overwrite' field is a
        // level option), so the previous run's six function graphs would stay behind next to the new
        // CustomEvents - 8 graphs against the DSL side's 2, which is exactly what the cross-method
        // comparison reported. Delete first so the step channel starts from zero.
        EditorCall(ctx, "delete_asset", new { path = a2 });
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Play1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "TextBlock", name = "Title", parent = "Root",
        }), "added", "add_widget_child TextBlock Title");
        SetWidgetText(ctx, a2, "Title", "UmgPlay1", "Play");
        CompileAndSave(ctx, a2);

        // the animation the graphs will address, created by the Q1 funnel
        var anim = EditorCall(ctx, "apply_asset_ir", new
        {
            assetType = "widget_animation",
            mode = "create",
            path = a2,
            definition = new
            {
                name = "FadeIn",
                length = 2.0,
                frameRate = new { numerator = 20, denominator = 1 },
            },
        });
        StepOk(ctx, anim, "success", "apply_asset_ir widget_animation FadeIn in Umg_Play1_A");

        // (graph name, call node, pinned scalar names) - each body lives in its own function graph
        (string Graph, string Call, string[] Pins)[] calls =
        {
            ("PlayFade", "PlayAnimation", new[] { "StartAtTime", "NumLoopsToPlay", "PlaybackSpeed" }),
            ("PlayRange", "PlayAnimationTimeRange", new[] { "StartAtTime", "EndAtTime" }),
            ("StopFade", "StopAnimation", Array.Empty<string>()),
            ("PauseFade", "PauseAnimation", Array.Empty<string>()),
            ("ScrubHalf", "SetAnimationCurrentTime", new[] { "InTime" }),
            ("CheckPlaying", "IsAnimationPlaying", Array.Empty<string>()),
            ("RunBackwards", "ReverseAnimation", Array.Empty<string>()),
        };
        var eventEntries = new Dictionary<string, (string EntryId, string ResultId, bool Pure, string BodyGraph)>();
        foreach ((string graph, string call, string[] pins) in calls)
        {
            // IsAnimationPlaying is the one call with a return value here: it stays a function
            // graph. The other six have no return value and no out parameter, and the unified
            // graph-kind route ([Event] and [Function] share one route, decided by signature)
            // makes that an EVENT - the DSL channel builds a CustomEvent for them, so the step
            // channel authors the same shape instead of forcing a function graph.
            bool pure = call == "IsAnimationPlaying";
            string bodyGraph = pure ? graph : "EventGraph";
            string entryId = "";
            string resultId = "";
            if (pure)
            {
                var f = CreateWidgetFunction(ctx, a2, graph,
                    new[] { new { name = "ReturnValue", type = "bool" } });
                entryId = f.EntryId;
                resultId = f.ResultId;
            }
            else
            {
                var created = EditorCall(ctx, "add_blueprint_node", new
                {
                    path = a2,
                    kind = "customevent",
                    name = graph,
                });
                ctx.AssertTrue(GetBool(created, "added"),
                    $"add_blueprint_node customevent {graph} on {a2}: {created.ToJsonString()}");
                entryId = GetStr(created, "nodeId");
            }
            eventEntries[graph] = (entryId, resultId, pure, bodyGraph);
        }

        // Second pass, bodies only: the DSL channel emits every graph entry before any body node, and
        // the cross-method comparison walks the node list by position. Authoring entry+body per
        // function put the step channel's EventGraph in a different order and reported 59 spurious
        // differences (run 20261128_2118), so the entries are created first and the bodies after.
        foreach ((string graph, string call, string[] pins) in calls)
        {
            var (entryId, resultId, pure, bodyGraph) = eventEntries[graph];
            var animGet = AddNode(ctx, a2, bodyGraph, "FadeIn", 100, 0, kind: "getter");
            var node = AddNode(ctx, a2, bodyGraph, call, 300, 0, "UserWidget");
            foreach (string pin in pins)
            {
                SetPinDefault(ctx, a2, node.nodeId, pin, "0");
            }
            // every call takes the animation through its generated variable, exactly like
            // the designer's drag-in (WidgetBlueprintCompiler.cpp:498-526)
            Connect(ctx, a2, animGet.nodeId, "ReturnValue", node.nodeId, "InAnimation");
            if (!pure)
            {
                Connect(ctx, a2, entryId, "then", node.nodeId, "execute");
            }
            else
            {
                Connect(ctx, a2, node.nodeId, "ReturnValue", resultId, "ReturnValue");
            }
        }

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);

        foreach (var call in calls)
        {
            bool pure = call.Call == "IsAnimationPlaying";
            if (pure)
            {
                bool hasCallNode = false;
                foreach (var node in ListWidgetGraph(ctx, a2, call.Graph))
                {
                    if (node?["class"]?.GetValue<string>() == "K2Node_CallFunction")
                    {
                        hasCallNode = true;
                        break;
                    }
                }
                ctx.AssertTrue(hasCallNode,
                    $"{a2} {call.Graph}: the '{call.Call}' node is missing from its function graph");
                continue;
            }

            // Event-shaped: the CustomEvent entry and its call both live in EventGraph, the same
            // place the DSL channel puts them.
            var eventNodes = ListWidgetGraph(ctx, a2, "EventGraph");
            bool hasEntry = false;
            bool hasCall = false;
            foreach (var node in eventNodes)
            {
                string cls = node?["class"]?.GetValue<string>() ?? "";
                if (cls == "K2Node_CustomEvent"
                    && (node?["title"]?.GetValue<string>() ?? "").Split('\n')[0].Trim() == call.Graph)
                {
                    hasEntry = true;
                }
                if (cls == "K2Node_CallFunction")
                {
                    hasCall = true;
                }
            }
            ctx.AssertTrue(hasEntry,
                $"{a2} EventGraph: no CustomEvent entry named '{call.Graph}'");
            ctx.AssertTrue(hasCall,
                $"{a2} EventGraph: the '{call.Call}' node is missing from the event graph");
        }


        // -- B-side: the same host shape, the same authored animation, and the same seven
        //    play-control function graphs. this.FadeIn resolves through the shared
        //    lowerer's data-arg hook into a FadeIn variable-get; the exec calls chain on
        //    into their result nodes (NoTrailingResult dropped - it was the shared flaw's
        //    B-side half). CheckPlaying is a bool function: the return lowers to
        //    call.ReturnValue -> result.ReturnValue, matching the step channel.
        const string b2 = "/Game/Tests/UE5_0/Umg_Play1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Play1_B");
        VerifyIrSnapshot(ctx, b2);
        VerifyIrSnapshot(ctx, a2, b2);
        ExpectSameWidgetIr(ctx, a2, b2, "Title");
        ExpectAnimationLength(ctx, a2, 2.0, 20);
        ExpectAnimationLength(ctx, b2, 2.0, 20);
    }

    // =====================================================================
    // local widget-graph helpers (the shape case 138 uses)
    // =====================================================================

    private static void ExpectAnimationLength(TestContext ctx, string hostPath,
        double expectedLength, int expectedFps)
    {
        var hostIr = EditorCall(ctx, "get_asset_ir", new { path = hostPath, level = "full" });
        StepOk(ctx, hostIr, "success", $"get_asset_ir {hostPath} animation references");
        string animationPath = hostIr["response"]?["definition"]?["animationReferences"]?[0]?["path"]
            ?.GetValue<string>() ?? "";
        ctx.AssertTrue(animationPath.Length > 0,
            $"get_asset_ir {hostPath}: no animation reference to read");

        var ir = EditorCall(ctx, "get_asset_ir", new { path = animationPath, level = "full" });
        StepOk(ctx, ir, "success", $"get_asset_ir {animationPath}");
        var definition = ir["response"]?["definition"];
        double length = definition?["length"]?.GetValue<double>() ?? -1.0;
        int numerator = definition?["frameRate"]?["numerator"]?.GetValue<int>() ?? 0;
        ctx.AssertTrue(System.Math.Abs(length - expectedLength) < 0.01,
            $"{animationPath}: expected length {expectedLength}, got {length}: {ir.ToJsonString()}");
        ctx.AssertTrue(numerator == expectedFps,
            $"{animationPath}: expected frameRate numerator {expectedFps}, got {numerator}: {ir.ToJsonString()}");
    }

    private static (string EntryId, string ResultId) CreateWidgetFunction(TestContext ctx,
        string assetPath, string funcName, object[]? outputs = null)
    {
        // outputs = the function return value; the result node grows a same-named input pin
        object payload = outputs is { Length: > 0 }
            ? new { path = assetPath, name = funcName, outputs }
            : new { path = assetPath, name = funcName };
        var created = EditorCall(ctx, "create_function_graph", payload);
        ctx.AssertTrue(GetBool(created, "created"),
            $"create_function_graph {funcName} on {assetPath}: {GetStr(created, "reason")}");

        string entryId = "", resultId = "";
        foreach (var node in ListWidgetGraph(ctx, assetPath, funcName))
        {
            string cls = node?["class"]?.GetValue<string>() ?? "";
            if (cls.Contains("FunctionEntry", StringComparison.Ordinal))
            {
                entryId = node["id"]?.GetValue<string>() ?? "";
            }
            else if (cls.Contains("FunctionResult", StringComparison.Ordinal))
            {
                resultId = node["id"]?.GetValue<string>() ?? "";
            }
        }
        ctx.AssertTrue(entryId != "" && resultId != "",
            $"create_function_graph {funcName} on {assetPath}: entry/result nodes not found");
        return (entryId, resultId);
    }

    private static JsonArray ListWidgetGraph(TestContext ctx, string assetPath, string graphName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new
        {
            path = assetPath,
            graphName,
        });
        ctx.AssertTrue(GetBool(listed, "found"),
            $"list_blueprint_graph {graphName} on {assetPath}: {GetStr(listed, "reason")}");

        var nodes = new JsonArray();
        foreach (var graph in listed["response"]?["graphs"]?.AsArray() ?? [])
        {
            foreach (var node in graph?["nodes"]?.AsArray() ?? [])
            {
                nodes.Add(node?.DeepClone());
            }
        }
        return nodes;
    }
}
