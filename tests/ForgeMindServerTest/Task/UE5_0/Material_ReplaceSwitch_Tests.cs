// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 112 - Material Replace And Pass Switches (UE 5.0)
//        - from the UE 5.0 material task doc "material - replace / render switch"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - replacement switch", which cannot be written in source)
//
// UMaterialExpressionLightmassReplace, UMaterialExpressionMaterialProxyReplace,
// UMaterialExpressionReflectionCapturePassSwitch, UMaterialExpressionConstant3Vector
// (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for all four classes above; the
//     doc's wider list (ShadowReplace / GIReplace / RayTracingQualitySwitch /
//     ShaderStageSwitch / PreviousFrameSwitch) also returns 1 match each but no
//     question asks for them.
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - LightmassReplace declares Realtime / Lightmass, matching the doc.
//       - MaterialProxyReplace declares Realtime / MaterialProxy, not the doc's
//         "Default / Proxy" (MaterialExpressionMaterialProxyReplace.h:17-21).
//       - ReflectionCapturePassSwitch declares Default / Reflection, not the doc's
//         "CapturePass / RealTime" (MaterialExpressionReflectionCapturePassSwitch.h:17-21).
//       - The doc's [Const3(...)] attribute form and LightmassReplace(...) call form
//         are not the material DSL surface (see the No. 75 note); the case uses
//         new Constant3Vector(...) and new Node { Pin = Source }.
//   * Asset names Mat_LMRep1_* / Mat_ProxyRep1_* / Mat_ReflSwitch1_* occur in no
//     existing case or baseline.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the per-node input wires of each question, plus this snapshot layer.
// =========================================================================

public sealed class Material_ReplaceSwitch : ITestCase
{
    public string Name => "Material Replace And Pass Switches (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 112;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_LightmassReplace(ctx);
        BuildQ2_MaterialProxyReplace(ctx);
        BuildQ3_ReflectionCapturePassSwitch(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: LightmassReplace(Realtime=Red, Lightmass=Blue) -> BaseColor
    // =====================================================================

    private static void BuildQ1_LightmassReplace(TestContext ctx)
    {
        // -- A-side: MCP step commands (per task spec) --
        const string a1 = "/Game/Tests/UE5_0/Mat_LMRep1_A";

        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = a1,
            domain = "Surface",
            blendMode = "Opaque",
        }), "created", "create_material Mat_LMRep1_A");

        string redId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionConstant3Vector",
            constant = "(R=1,G=0,B=0)",
        }), "add Constant3Vector(1,0,0)");

        string blueId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionConstant3Vector",
            constant = "(R=0,G=0,B=1)",
        }), "add Constant3Vector(0,0,1)");

        string switchId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionLightmassReplace",
        }), "add MaterialExpressionLightmassReplace");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = redId,
            fromPin = "",
            toExpression = switchId,
            toPin = "Realtime",
        }), "connected", "connect Red -> LightmassReplace.Realtime");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = blueId,
            fromPin = "",
            toExpression = switchId,
            toPin = "Lightmass",
        }), "connected", "connect Blue -> LightmassReplace.Lightmass");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = switchId,
            fromPin = "",
            toExpression = "Material",
            toPin = "BaseColor",
        }), "connected", "connect LightmassReplace -> Material.BaseColor");

        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = a1 }),
            "compiled", "compile_material Mat_LMRep1_A");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = a1 }),
            "saved", "save_asset Mat_LMRep1_A");
        ExpectExpressions(ctx, a1,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionLightmassReplace", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionLightmassReplace");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionLightmassReplace", "Realtime", "Lightmass");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_LMRep1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Mat_LMRep1_B");
        ExpectExpressions(ctx, b1,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionLightmassReplace", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionLightmassReplace");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionLightmassReplace", "Realtime", "Lightmass");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: MaterialProxyReplace(Realtime=White, MaterialProxy=Gray) -> BaseColor
    // =====================================================================

    private static void BuildQ2_MaterialProxyReplace(TestContext ctx)
    {
        // -- A-side: MCP step commands (per task spec) --
        const string a2 = "/Game/Tests/UE5_0/Mat_ProxyRep1_A";

        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = a2,
            domain = "Surface",
            blendMode = "Opaque",
        }), "created", "create_material Mat_ProxyRep1_A");

        string whiteId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a2,
            expressionClass = "MaterialExpressionConstant3Vector",
            constant = "(R=1,G=1,B=1)",
        }), "add Constant3Vector(1,1,1)");

        string grayId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a2,
            expressionClass = "MaterialExpressionConstant3Vector",
            constant = "(R=0.2,G=0.2,B=0.2)",
        }), "add Constant3Vector(0.2,0.2,0.2)");

        string switchId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a2,
            expressionClass = "MaterialExpressionMaterialProxyReplace",
        }), "add MaterialExpressionMaterialProxyReplace");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a2,
            fromExpression = whiteId,
            fromPin = "",
            toExpression = switchId,
            toPin = "Realtime",
        }), "connected", "connect White -> MaterialProxyReplace.Realtime");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a2,
            fromExpression = grayId,
            fromPin = "",
            toExpression = switchId,
            toPin = "MaterialProxy",
        }), "connected", "connect Gray -> MaterialProxyReplace.MaterialProxy");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a2,
            fromExpression = switchId,
            fromPin = "",
            toExpression = "Material",
            toPin = "BaseColor",
        }), "connected", "connect MaterialProxyReplace -> Material.BaseColor");

        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = a2 }),
            "compiled", "compile_material Mat_ProxyRep1_A");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = a2 }),
            "saved", "save_asset Mat_ProxyRep1_A");
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionMaterialProxyReplace", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionMaterialProxyReplace");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionMaterialProxyReplace", "Realtime", "MaterialProxy");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_ProxyRep1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Mat_ProxyRep1_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionMaterialProxyReplace", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionMaterialProxyReplace");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionMaterialProxyReplace", "Realtime", "MaterialProxy");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: ReflectionCapturePassSwitch(Default=Red, Reflection=Green) -> BaseColor
    // =====================================================================

    private static void BuildQ3_ReflectionCapturePassSwitch(TestContext ctx)
    {
        // -- A-side: MCP step commands (per task spec) --
        const string a3 = "/Game/Tests/UE5_0/Mat_ReflSwitch1_A";

        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = a3,
            domain = "Surface",
            blendMode = "Opaque",
        }), "created", "create_material Mat_ReflSwitch1_A");

        string redId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a3,
            expressionClass = "MaterialExpressionConstant3Vector",
            constant = "(R=1,G=0,B=0)",
        }), "add Constant3Vector(1,0,0)");

        string greenId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a3,
            expressionClass = "MaterialExpressionConstant3Vector",
            constant = "(R=0,G=1,B=0)",
        }), "add Constant3Vector(0,1,0)");

        string switchId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a3,
            expressionClass = "MaterialExpressionReflectionCapturePassSwitch",
        }), "add MaterialExpressionReflectionCapturePassSwitch");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a3,
            fromExpression = redId,
            fromPin = "",
            toExpression = switchId,
            toPin = "Default",
        }), "connected", "connect Red -> ReflectionCapturePassSwitch.Default");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a3,
            fromExpression = greenId,
            fromPin = "",
            toExpression = switchId,
            toPin = "Reflection",
        }), "connected", "connect Green -> ReflectionCapturePassSwitch.Reflection");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a3,
            fromExpression = switchId,
            fromPin = "",
            toExpression = "Material",
            toPin = "BaseColor",
        }), "connected", "connect ReflectionCapturePassSwitch -> Material.BaseColor");

        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = a3 }),
            "compiled", "compile_material Mat_ReflSwitch1_A");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = a3 }),
            "saved", "save_asset Mat_ReflSwitch1_A");
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionReflectionCapturePassSwitch", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionReflectionCapturePassSwitch");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionReflectionCapturePassSwitch", "Default", "Reflection");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_ReflSwitch1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Mat_ReflSwitch1_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionReflectionCapturePassSwitch", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionReflectionCapturePassSwitch");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionReflectionCapturePassSwitch", "Default", "Reflection");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
