// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

namespace ForgeMindServer.Test.Demo.Scripts;

/// <summary>
/// Order 15 — a vector parameter, wired to base colour one command at a time.
/// <para>Basis: No. 121 <c>Material Vector Parameter</c> question 1 (A side, the step commands):
/// <c>MaterialExpressionVectorParameter</c> named <c>Tint</c> with <c>defaultValue</c>
/// <c>1,0,0,1</c>, linked to <c>Material.BaseColor</c>, then compiled. The turns here are that
/// question's commands, minus the save: a recording needs the compiled material on screen, not a
/// saved asset.</para>
/// <para>The engine facts are the case file's own: the parameter keys are <c>name</c> /
/// <c>defaultValue</c>, the vector parameter is exposed as R / G / B / A plus DefaultValue, and the
/// material's output pin is <c>BaseColor</c>.</para>
/// <para>Result confirmation: turn 6. The graph is read back through <c>get_asset_ir</c> at
/// <c>level=graph</c> — the same read the case uses in <c>ExpectExpressions</c> /
/// <c>ExpectOutputLink</c> — so the last row on screen is the built graph's own answer, not the
/// script's claim.</para>
/// <para>Six turns: a clear, a create, one node, one wire, a compile and the read-back. The clear is
/// optional by design (a re-recording rebuilds the same asset, so the previous one has to go first;
/// nothing to clear is the normal case on a first run).</para>
/// </summary>
public sealed class VisVectorParameterDemo : IDemoScript
{
    private const string Target = "/Game/Tests/Video/Ep07/Vis_VecParam_M";

    public override string Name => "逐步骤做向量参数：Tint 接基础色";

    public override int Order => 15;

    public override IReadOnlyList<DemoTurn> Lines =>
    [
        DemoStep.Clear("清掉上一次的同名材质，重录一遍", "Clear the same material from a previous take", Target),

        DemoStep.Do("建一个表面材质，不透明", "Create a surface material, opaque", "editor",
            DemoStep.Editor("create_material", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["domain"] = "Surface",
                ["blendMode"] = "Opaque",
            }), result: ["created"]),

        DemoStep.Do("加一个向量参数节点，名字叫 Tint，默认红", "Add a vector parameter named Tint, red by default", "editor",
            DemoStep.Editor("add_material_expression", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["expressionClass"] = "MaterialExpressionVectorParameter",
                ["name"] = "Tint",
                ["defaultValue"] = "1,0,0,1",
            }), result: ["expressionId", "expressionClass"]),

        DemoStep.Do("Tint 接进基础色", "Wire Tint into base colour", "editor",
            DemoStep.Editor("connect_material_pins", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["fromExpression"] = DemoStep.Ref(3),
                ["fromPin"] = "",
                ["toExpression"] = "Material",
                ["toPin"] = "BaseColor",
            }), result: ["connected"]),

        DemoStep.Do("编译材质", "Compile the material", "editor",
            DemoStep.Editor("compile_material", new Dictionary<string, object>
            {
                ["path"] = Target,
            }), result: ["compiled", "materialState"]),

        DemoStep.Do("读回材质图：这个参数和这条线", "Read the graph back: that parameter and that wire", "editor",
            DemoStep.Editor("get_asset_ir", new Dictionary<string, object>
            {
                ["path"] = Target,
                ["level"] = "graph",
            }), result: ["success", "response"]),
    ];
}
