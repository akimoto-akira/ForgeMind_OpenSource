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
//   * The B-side [Function] bodies calling this.PlayAnimation(this.FadeIn, ...) are NOT
//     restated: lowering a this-call on a non-widget member (the animation field) crashes the
//     translator (NullReferenceException, measured offline with ForgeMind.SpkTool translate).
//     That gap stays on the doc's ledger; the play-control graphs are authored on the step
//     channel only, and the B-side host carries the authored animation itself.
//   * No mis-touch comparison (VerifyIrSnapshot) here - inserted only when the user names
//     the file (spec section 9).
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

    // Q1: the standalone widget_animation request is refused (an animation is UMG data
    // inside a widget blueprint); the in-host create lands, and the DSL authors the same
    // animation through the authored [WidgetAnimation] attribute.
    private static void BuildQ1_AnimationLivesInItsHost(TestContext ctx)
    {
        const string host = "/Game/Tests/UE5_0/Umg_Anim1_Host";
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = host, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Anim1_Host");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = host, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = host, @class = "TextBlock", name = "Title", parent = "Root",
        }), "added", "add_widget_child TextBlock Title");
        SetWidgetText(ctx, host, "Title", "UmgAnim1", "Fade target");
        CompileAndSave(ctx, host);

        // negative: a standalone path addresses no widget blueprint and no animation
        var standalone = EditorCall(ctx, "apply_asset_ir", new
        {
            assetType = "widget_animation",
            mode = "create",
            path = "/Game/Tests/UE5_0/Umg_Anim1_A",
            definition = new
            {
                name = "FadeIn",
                length = 1.5,
                frameRate = new { numerator = 30, denominator = 1 },
            },
        });
        ctx.AssertTrue(!GetBool(standalone, "success"),
            $"a standalone widget_animation create was accepted (an animation has no package of " +
            $"its own): {standalone.ToJsonString()}");

        // positive: the same create names the host, and the animation lands inside it
        var inHost = EditorCall(ctx, "apply_asset_ir", new
        {
            assetType = "widget_animation",
            mode = "create",
            path = host,
            definition = new
            {
                name = "FadeIn",
                length = 1.5,
                frameRate = new { numerator = 30, denominator = 1 },
            },
        });
        StepOk(ctx, inHost, "success", "apply_asset_ir widget_animation FadeIn in Umg_Anim1_Host");
        ctx.AssertTrue(TryGetInt(inHost, "animationCount", out var created) && created == 1,
            $"the in-host create should report animationCount=1, got {created}: {inHost.ToJsonString()}");


        // -- B-side: the authored [WidgetAnimation] attribute creates the same-named
        //    animation inside its own host blueprint --
        const string b1 = "/Game/Tests/UE5_0/Umg_Anim1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Anim1_B");
        ExpectSameWidgetIr(ctx, host, b1, "Title");
    }

    // Q2: the play-control surface on the step channel - one function graph per call,
    // the two PlayAnimation scalars pinned, every node in the graph where the designer
    // executes it.
    private static void BuildQ2_PlayControlGraphs(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Play1_A";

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
            ("PlayFade", "PlayAnimation", new[] { "StartAtTime", "NumLoopsToPlay", "PlayRate" }),
            ("PlayRange", "PlayAnimationTimeRange", new[] { "StartAtTime", "EndAtTime" }),
            ("StopFade", "StopAnimation", Array.Empty<string>()),
            ("PauseFade", "PauseAnimation", Array.Empty<string>()),
            ("ScrubHalf", "SetAnimationCurrentTime", new[] { "Time" }),
            ("CheckPlaying", "IsAnimationPlaying", Array.Empty<string>()),
            ("RunBackwards", "ReverseAnimation", Array.Empty<string>()),
        };
        foreach ((string graph, string call, string[] pins) in calls)
        {
            var f = CreateWidgetFunction(ctx, a2, graph);
            var node = AddNode(ctx, a2, graph, call, 300, 0, "UserWidget");
            foreach (string pin in pins)
            {
                SetPinDefault(ctx, a2, node.nodeId, pin, "0");
            }
            Connect(ctx, a2, f.EntryId, "then", node.nodeId, "execute");
        }

        CompileAndSave(ctx, a2);

        var ir = EditorCall(ctx, "get_asset_ir", new { path = a2, level = "graph" });
        StepOk(ctx, ir, "success", "get_asset_ir Umg_Play1_A");
        string irText = ir.ToJsonString();
        foreach (string call in new[]
        {
            "PlayAnimation", "PlayAnimationTimeRange", "StopAnimation",
            "PauseAnimation", "SetAnimationCurrentTime", "IsAnimationPlaying", "ReverseAnimation",
        })
        {
            ctx.AssertTrue(irText.Contains(call, StringComparison.Ordinal),
                $"get_asset_ir Umg_Play1_A: the '{call}' node is missing from its function graph");
        }


        // -- B-side: the same host shape with the authored animation; the function bodies
        //    calling this.<animation> are deliberately absent (translator NRE gap, see header) --
        const string b2 = "/Game/Tests/UE5_0/Umg_Play1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Play1_B");
        ExpectSameWidgetIr(ctx, a2, b2, "Title");
    }

    // =====================================================================
    // local widget-graph helpers (the shape case 138 uses)
    // =====================================================================

    private static (string EntryId, string ResultId) CreateWidgetFunction(TestContext ctx,
        string assetPath, string funcName)
    {
        var created = EditorCall(ctx, "create_function_graph", new
        {
            path = assetPath,
            name = funcName,
        });
        ctx.AssertTrue(GetBool(created, "created"),
            $"create_function_graph {funcName} on {assetPath}: {GetStr(created, "reason")}");

        string entryId = "", resultId = "";
        foreach (var node in ListWidgetGraph(ctx, assetPath, funcName))
        {
            string cls = node?["class"]?.GetValue<string>() ?? "";
            if (cls.Contains("FunctionEntry", StringComparison.Ordinal))
            {
                entryId = node["nodeId"]?.GetValue<string>() ?? "";
            }
            else if (cls.Contains("FunctionResult", StringComparison.Ordinal))
            {
                resultId = node["nodeId"]?.GetValue<string>() ?? "";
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
            graph = graphName,
        });
        StepOk(ctx, listed, "success", $"list_blueprint_graph {assetPath} {graphName}");
        return listed["response"]?["nodes"]?.AsArray() ?? [];
    }
}
