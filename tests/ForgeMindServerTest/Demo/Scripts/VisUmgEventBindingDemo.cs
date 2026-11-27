// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

namespace ForgeMindServer.Test.Demo.Scripts;

/// <summary>
/// Order 8 — a button's click wired one command at a time, so each command is its own visible
/// change in the designer.
/// <para>Basis: No. 138 <c>UMG Events And Delegate Binding</c> question 1, the A side (the step
/// channel), completed 2026-11-22. The script used to play that question's B side instead: one DSL
/// block that declared the widget blueprint, bound <c>StartButton.OnClicked</c> in the button's
/// initialiser and filled the handler body, with the whole tree appearing at once. That is honest
/// about the syntax but poor as a picture — one row on screen, one jump in the editor, everything
/// already there. The owner asked for the step form (2026-11-25: "the DSL is not visually friendly
/// for expression"), so every command the bridge accepts is now its own turn: asset, canvas,
/// button, slot, label, text, function, terminals, print node, its string, two wires, the bound
/// event, its call node, one wire, compile, save.</para>
/// <para>Engine fact the case settled (UMGDetailCustomizations.cpp:801-829): <c>Button.OnClicked</c>
/// is a multicast <c>FMulticastDelegateProperty</c>, so it lowers to a
/// <c>UK2Node_ComponentBoundEvent</c> in the event graph, not to an entry in the property binding
/// table. The step channel therefore binds it through <c>add_blueprint_node</c> with
/// <c>kind=componentBoundEvent</c>, which is the same command the DSL's inline <c>+=</c> runs
/// through — <c>add_widget_binding</c>'s multicast branch builds a quietly different node that
/// reads back identically but does not show as bound in the designer.</para>
/// <para>A handler is not pure, so its body lives in a function graph, not on the event graph: the
/// bound event's <c>then</c> wire calls a call node of that function, and the function's own
/// <c>entry → PrintString → result</c> chain is what the designer executes.</para>
/// <para>Ordering note: <c>create_function_graph</c> answers with the graph, not with its node ids,
/// so turn 10 lists the graph and turns 13 / 14 take the terminals from that listing
/// (<see cref="DemoStep.Entry"/> / <see cref="DemoStep.Result"/>). Every other id travels between
/// turns as <c>${n.id}</c>: the print node at 11, the bound event at 15, its call node at 16.</para>
/// <para>Result confirmation: turn 20. The saved asset is read back from disk through the
/// <c>asset</c> tool at <c>action=read_ir</c> / <c>level=graph</c> — the same read the case uses to
/// assert the event node and the executed function body — so the last row on screen answers for
/// the asset, not for the script.</para>
/// </summary>
public sealed class VisUmgEventBindingDemo : IDemoScript
{
    private const string AssetName = "Vis_UmgEvent_W";

    private const string Target = "/Game/Tests/Video/Ep08/" + AssetName;

    /// <summary>The text namespace both channels share for this widget's label.</summary>
    private const string TextNamespace = "VisUmgEvent";

    /// <summary>The on-disk form the offline <c>asset</c> tool takes: an absolute .uasset path.</summary>
    private static readonly string OnDisk = Path.Combine(
        BlueprintTestHelper.ContentRoot, "Tests", "Video", "Ep08", AssetName + ".uasset");

    public override string Name => "逐步骤绑按钮点击：控件树、函数体、事件节点一条命令一步";

    public override int Order => 8;

    public override IReadOnlyList<DemoTurn> Lines =>
    [
        DemoStep.Clear("清掉上一次的同名控件蓝图，重录一遍", "Clear the same widget blueprint from a previous take", Target),

        DemoStep.Do("建一个控件蓝图：父类是 UserWidget", "Create a widget blueprint: parent class UserWidget", "editor",
            DemoStep.Editor("create_blueprint", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["parentClass"] = "UserWidget",
            }), result: ["created", "path", "parentClass"]),

        DemoStep.Do("在设计器里打开它：左边是控件树，右边是预览", "Open it in the designer: the widget tree on the left, the preview on the right", "editor",
            DemoStep.Editor("open_asset", new Dictionary<string, object>
            {
                ["path"] = Target,
            }), result: ["opened"]),

        DemoStep.Do("放一个画布当根：控件都长在它上面", "Put a canvas down as the root: everything else grows on it", "editor",
            DemoStep.Editor("add_widget_child", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["class"] = "CanvasPanel",
                ["name"] = "Root",
            }), result: ["added"]),

        DemoStep.Do("画布下挂一个按钮", "Hang a button under the canvas", "editor",
            DemoStep.Editor("add_widget_child", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["class"] = "Button",
                ["name"] = "StartButton",
                ["parent"] = "Root",
            }), result: ["added"]),

        DemoStep.Do("把按钮贴到画布底部", "Pin the button to the bottom of the canvas", "editor",
            DemoStep.Editor("set_widget_slot_property", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["widget"] = "StartButton",
                ["property"] = "align",
                ["value"] = "Bottom",
            }), result: ["set"]),

        DemoStep.Do("按钮里放一个文本块：按钮得有字", "Give the button a text block: a button needs a face", "editor",
            DemoStep.Editor("add_widget_child", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["class"] = "TextBlock",
                ["name"] = "StartText",
                ["parent"] = "StartButton",
            }), result: ["added"]),

        DemoStep.Do("写成 Start：一段带本地化身份的 FText", "Write Start on it: one FText with a localisation identity", "editor",
            DemoStep.Editor("set_component_property", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["component"] = "StartText",
                ["property"] = "Text",
                ["value"] = new Dictionary<string, object>
                {
                    ["namespace"] = TextNamespace,
                    ["key"] = "StartText",
                    ["source"] = "Start",
                },
            }), result: ["set"]),

        DemoStep.Do("声明处理函数 OnStartClicked：点击落到这里", "Declare the handler OnStartClicked: the click lands here", "editor",
            DemoStep.Editor("create_function_graph", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["name"] = "OnStartClicked",
            }), result: ["created", "compileMessages"]),

        DemoStep.Do("看一眼这张图：入口节点和返回节点", "Look at the graph: its entry and its return node", "editor",
            DemoStep.Editor("list_blueprint_graph", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["graphName"] = "OnStartClicked",
            }), result: ["found", "graphs"]),

        DemoStep.Do("函数体里放一个打印节点", "Place a print node in the body", "editor",
            DemoStep.Editor("add_blueprint_node", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["graphName"] = "OnStartClicked",
                ["name"] = "PrintString",
                ["class"] = "KismetSystemLibrary",
                ["x"] = 300,
                ["y"] = 0,
            }), result: ["nodeId", "nodeClass", "graph"]),

        DemoStep.Do("它要打印的是 started", "What it prints is started", "editor",
            DemoStep.Editor("set_pin_default_value", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["node"] = DemoStep.Ref(11),
                ["pin"] = "InString",
                ["value"] = "started",
            })),

        DemoStep.Do("从函数入口接到打印", "Wire the function's entry into the print", "editor",
            DemoStep.Editor("connect_blueprint_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromNode"] = DemoStep.Entry(10),
                ["fromPin"] = "then",
                ["toNode"] = DemoStep.Ref(11),
                ["toPin"] = "execute",
            })),

        DemoStep.Do("再从打印接回返回节点：这条执行链才算闭合", "Close the path into the return node: now the chain runs", "editor",
            DemoStep.Editor("connect_blueprint_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromNode"] = DemoStep.Ref(11),
                ["fromPin"] = "then",
                ["toNode"] = DemoStep.Result(10),
                ["toPin"] = "execute",
            })),

        DemoStep.Do("把按钮的 OnClicked 绑成事件：事件图里长出 OnClicked 节点",
            "Bind the button's OnClicked: an OnClicked node grows in the event graph", "editor",
            DemoStep.Editor("add_blueprint_node", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["kind"] = "componentBoundEvent",
                ["component"] = "StartButton",
                ["function"] = "OnClicked",
            }), result: ["added", "nodeId"]),

        DemoStep.Do("再放一个调用节点：事件要喊一声 OnStartClicked", "Place a call node: the event has to call OnStartClicked", "editor",
            DemoStep.Editor("add_blueprint_node", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["graphName"] = "EventGraph",
                ["name"] = "OnStartClicked",
                ["x"] = 500,
                ["y"] = 0,
            }), result: ["nodeId", "nodeClass"]),

        DemoStep.Do("事件接到调用节点：点击 → 函数，线连上了", "Wire the event into the call: click → function, the line is in", "editor",
            DemoStep.Editor("connect_blueprint_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromNode"] = DemoStep.Ref(15),
                ["fromPin"] = "then",
                ["toNode"] = DemoStep.Ref(16),
                ["toPin"] = "execute",
            })),

        DemoStep.Do("编译：让引擎检查这棵树和这两张图", "Compile: let the engine check the tree and both graphs", "editor",
            DemoStep.Editor("compile_blueprint", new Dictionary<string, object>
            {
                ["path"] = Target,
            })),

        DemoStep.Do("保存资产", "Save the asset", "editor",
            DemoStep.Editor("save_asset", new Dictionary<string, object>
            {
                ["path"] = Target,
            }), result: ["saved", "count"]),

        DemoStep.Do("读回这个资产：事件节点和函数都在图里", "Read the asset back: the event node and the function are in the graph", "asset",
            new Dictionary<string, object>
            {
                ["action"] = "read_ir",
                ["path"] = OnDisk,
                ["level"] = "graph",
            }, result: ["assetType", "level"]),
    ];
}
