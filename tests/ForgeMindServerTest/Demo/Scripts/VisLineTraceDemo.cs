// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

namespace ForgeMindServer.Test.Demo.Scripts;

/// <summary>
/// Order 9 — a line trace is built one command at a time: each command is its own visible
/// change in the function graph, so the recording shows "instruction → tool → engine change".
/// <para>Basis: No. 41 <c>Blueprint Line Trace</c> task 1, the A side (the step channel). The
/// entry flipped from in-progress to done this week (第九期.md, the six items completed in the
/// 2026-11-23～11-29 window: Engine List, DataAsset, DataTable, Input, LineTrace, Timeline).</para>
/// <para>Engine fact the case settled: the editor's "Line Trace By Channel" node is
/// <c>UKismetSystemLibrary::LineTraceSingle</c> (DisplayName meta), addressed through
/// <c>class=KismetSystemLibrary</c>; <c>ETraceTypeQuery</c> enumerators are hidden and display
/// through the project's collision settings, so the pin default carries the enumerator name
/// <c>TraceTypeQuery1</c>, not the display string "Visibility".</para>
/// <para>Fold-in detail worth seeing: the trace's bool return goes straight into
/// <c>PrintString.InString</c> — the engine inserts <c>Conv_BoolToString</c> (BlueprintAutocast)
/// by itself, which is why no manual conversion node appears.</para>
/// <para>Ordering note: <c>create_function_graph</c> answers with the graph, not with its node
/// ids, so turn 5 lists the graph and turns 10–15 take the terminals from that listing
/// (<see cref="DemoStep.Entry"/> / <see cref="DemoStep.Result"/>). The trace node id travels as
/// <c>${6.id}</c> and the print node id as <c>${8.id}</c>.</para>
/// <para>Result confirmation: turn 17. The saved asset is read back from disk through the
/// <c>asset</c> tool at <c>action=read_ir</c> / <c>level=graph</c>, so the last row on screen
/// answers for the asset rather than for the script.</para>
/// </summary>
public sealed class VisLineTraceDemo : IDemoScript
{
    private const string AssetName = "Trace_Single_W";

    private const string Target = "/Game/Tests/Video/Ep09/" + AssetName;

    /// <summary>The on-disk form the offline <c>asset</c> tool takes: an absolute .uasset path.</summary>
    private static readonly string OnDisk = Path.Combine(
        BlueprintTestHelper.ContentRoot, "Tests", "Video", "Ep09", AssetName + ".uasset");

    public override string Name => "逐步骤做线迹查询：起点到终点打一条可见性射线";

    public override int Order => 9;

    public override IReadOnlyList<DemoTurn> Lines =>
    [
        DemoStep.Clear("清掉上一次的同名蓝图，重录一遍", "Clear the same blueprint from a previous take", Target),

        DemoStep.Do("建一个蓝图：父类是 Actor", "Create a blueprint: parent class Actor", "editor",
            DemoStep.Editor("create_blueprint", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["parentClass"] = "Actor",
            }), result: ["created", "path", "parentClass"]),

        DemoStep.Do("在编辑器里打开它", "Open it in the editor", "editor",
            DemoStep.Editor("open_asset", new Dictionary<string, object>
            {
                ["path"] = Target,
            }), result: ["opened"]),

        DemoStep.Do("建函数 Shoot：起点和终点两个向量进参", "Create the function Shoot: a start and an end vector come in", "editor",
            DemoStep.Editor("create_function_graph", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["name"] = "Shoot",
                ["params"] = new object[]
                {
                    new { name = "Start", type = "vector" },
                    new { name = "End", type = "vector" },
                },
            }), result: ["created", "compileMessages"]),

        DemoStep.Do("看一眼这张图：入口和返回两个端点", "Look at the graph: its entry and its return node", "editor",
            DemoStep.Editor("list_blueprint_graph", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["graphName"] = "Shoot",
            }), result: ["found", "graphs"]),

        DemoStep.Do("放一个线迹节点：按通道查这一条线", "Place a trace node: look along this line by channel", "editor",
            DemoStep.Editor("add_blueprint_node", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["graphName"] = "Shoot",
                ["name"] = "LineTraceSingle",
                ["class"] = "KismetSystemLibrary",
                ["x"] = 300,
                ["y"] = 0,
            }), result: ["nodeId", "nodeClass", "graph"]),

        DemoStep.Do("通道选 TraceTypeQuery1：这个工程里它就是 Visibility", "Set the channel to TraceTypeQuery1: in this project that is Visibility", "editor",
            DemoStep.Editor("set_pin_default_value", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["node"] = DemoStep.Ref(6),
                ["pin"] = "TraceChannel",
                ["value"] = "TraceTypeQuery1",
            })),

        DemoStep.Do("再放一个打印节点：命没命得说得出来", "Place a print node: the answer has to be said out loud", "editor",
            DemoStep.Editor("add_blueprint_node", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["graphName"] = "Shoot",
                ["name"] = "PrintString",
                ["class"] = "KismetSystemLibrary",
                ["x"] = 550,
                ["y"] = 0,
            }), result: ["nodeId", "nodeClass"]),

        DemoStep.Do("起点接到线迹的 Start", "Wire the start into the trace's Start", "editor",
            DemoStep.Editor("connect_blueprint_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromNode"] = DemoStep.Entry(5),
                ["fromPin"] = "Start",
                ["toNode"] = DemoStep.Ref(6),
                ["toPin"] = "Start",
            })),

        DemoStep.Do("终点接到线迹的 End", "Wire the end into the trace's End", "editor",
            DemoStep.Editor("connect_blueprint_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromNode"] = DemoStep.Entry(5),
                ["fromPin"] = "End",
                ["toNode"] = DemoStep.Ref(6),
                ["toPin"] = "End",
            })),

        DemoStep.Do("执行线接进线迹：入口先走到这里", "Wire execution into the trace: the entry runs into it", "editor",
            DemoStep.Editor("connect_blueprint_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromNode"] = DemoStep.Entry(5),
                ["fromPin"] = "then",
                ["toNode"] = DemoStep.Ref(6),
                ["toPin"] = "execute",
            })),

        DemoStep.Do("线迹的返回值接到打印：布尔自己转成字符串", "Wire the trace's return into the print: the bool converts itself", "editor",
            DemoStep.Editor("connect_blueprint_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromNode"] = DemoStep.Ref(6),
                ["fromPin"] = "ReturnValue",
                ["toNode"] = DemoStep.Ref(8),
                ["toPin"] = "InString",
            })),

        DemoStep.Do("线迹的执行出口接到打印", "Wire the trace's execution out into the print", "editor",
            DemoStep.Editor("connect_blueprint_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromNode"] = DemoStep.Ref(6),
                ["fromPin"] = "then",
                ["toNode"] = DemoStep.Ref(8),
                ["toPin"] = "execute",
            })),

        DemoStep.Do("打印再接到返回节点：这条链才算闭合", "Close the path into the return node: now the chain runs", "editor",
            DemoStep.Editor("connect_blueprint_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromNode"] = DemoStep.Ref(8),
                ["fromPin"] = "then",
                ["toNode"] = DemoStep.Result(5),
                ["toPin"] = "execute",
            })),

        DemoStep.Do("编译：让引擎检查这张图", "Compile: let the engine check this graph", "editor",
            DemoStep.Editor("compile_blueprint", new Dictionary<string, object>
            {
                ["path"] = Target,
            })),

        DemoStep.Do("保存资产", "Save the asset", "editor",
            DemoStep.Editor("save_asset", new Dictionary<string, object>
            {
                ["path"] = Target,
            }), result: ["saved", "count"]),

        DemoStep.Do("读回这个资产：线迹节点和它的连线都在图里", "Read the asset back: the trace node and its wires are in the graph", "asset",
            new Dictionary<string, object>
            {
                ["action"] = "read_ir",
                ["path"] = OnDisk,
                ["level"] = "graph",
            }, result: ["assetType", "level"]),
    ];
}