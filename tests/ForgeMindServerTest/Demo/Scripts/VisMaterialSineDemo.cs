// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

namespace ForgeMindServer.Test.Demo.Scripts;

/// <summary>
/// Order 6 — a material that breathes, built one command at a time.
/// <para>Basis: No. 106 <c>Material Math Functions</c> question 1 (A side, the step commands):
/// <c>MaterialExpressionTime</c> into <c>MaterialExpressionSine</c>, the sine wired to
/// EmissiveColor, then compile and save. The turns here are that question's commands, minus the
/// save: a recording needs the compiled material on screen, not a saved asset.</para>
/// <para>The doc's own wording is honoured where the engine and the doc disagree, the same way the
/// case file records it: Sine takes a single <c>Input</c>, and the material's output pin is
/// <c>EmissiveColor</c>.</para>
/// <para>Result confirmation: turn 7. The graph is read back through <c>get_asset_ir</c> at
/// <c>level=graph</c> — the same read the case uses in <c>ExpectExpressions</c> — so the last row on
/// screen is the built graph's own answer, not the script's claim.</para>
/// <para>Seven turns, not six: the case needs a create, two nodes, two wires, a compile and the
/// read-back. The sixth-turn ceiling (window 520x420, no auto-scroll) was raised by one for this
/// script on the user's ruling of 2026-11-09, recorded in the episode's topic note.</para>
/// </summary>
public sealed class VisMaterialSineDemo : IDemoScript
{
    private const string Target = "/Game/Tests/Video/Ep06/Vis_SinOsc_M";

    public override string Name => "逐步骤做时间正弦：自发光呼吸";

    public override int Order => 6;

    public override IReadOnlyList<DemoTurn> Lines =>
    [
        DemoStep.Do("建一个表面材质，不透明", "Create a surface material, opaque", "editor",
            DemoStep.Editor("create_material", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["domain"] = "Surface",
                ["blendMode"] = "Opaque",
            }), result: ["created"]),

        DemoStep.Do("加一个时间节点：秒数往前走", "Add a Time node: the seconds move forward", "editor",
            DemoStep.Editor("add_material_expression", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["expressionClass"] = "MaterialExpressionTime",
            }), result: ["expressionId", "expressionClass"]),

        DemoStep.Do("加一个正弦节点：把时间折成波", "Add a Sine node: time folded into a wave", "editor",
            DemoStep.Editor("add_material_expression", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["expressionClass"] = "MaterialExpressionSine",
            }), result: ["expressionId", "expressionClass"]),

        DemoStep.Do("时间接进正弦的输入", "Feed Time into Sine's input", "editor",
            DemoStep.Editor("connect_material_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromExpression"] = DemoStep.Ref(2),
                ["fromPin"] = "",
                ["toExpression"] = DemoStep.Ref(3),
                ["toPin"] = "Input",
            }), result: ["connected"]),

        DemoStep.Do("正弦接到自发光：亮度开始呼吸", "Sine into emissive: the glow starts breathing", "editor",
            DemoStep.Editor("connect_material_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromExpression"] = DemoStep.Ref(3),
                ["fromPin"] = "",
                ["toExpression"] = "Material",
                ["toPin"] = "EmissiveColor",
            }), result: ["connected"]),

        DemoStep.Do("编译材质", "Compile the material", "editor",
            DemoStep.Editor("compile_material", new Dictionary<string, object>
            {
                ["path"] = Target,
            }), result: ["compiled", "materialState"]),

        DemoStep.Do("读回材质图：两个节点和这条链", "Read the graph back: two nodes and that chain", "editor",
            DemoStep.Editor("get_asset_ir", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["level"] = "graph",
            }), result: ["success", "response"]),
    ];
}
