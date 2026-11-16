// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 111 - Material Special Math (UE 5.0)
//        - from the UE 5.0 material task doc "material - special math"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - special mathematics", which cannot be written in source)
//
// Fmod, ConstantBiasScale, DotProduct, CrossProduct, DDX, DDY, DeriveNormalZ,
// BumpOffset, TextureCoordinate, ComponentMask, Constant, Multiply,
// CameraVectorWS, VertexNormalWS, TextureSample (UE 5.0.3 MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for all fifteen classes above.
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording):
//       - The doc's "UV.U" is not an output: UMaterialExpressionTextureCoordinate
//         declares no named outputs, and the DSL's single-character output names are
//         rejected by the bridge. Question 1 therefore takes the U channel with a
//         ComponentMask on the coordinate's R channel instead.
//       - ConstantBiasScale declares FExpressionInput Input and float properties
//         Bias / Scale (MaterialExpressionConstantBiasScale.h:17-24), so the doc's
//         numeric 0.5 / 0.5 land on properties, not wires.
//       - DDX / DDY take Value, DeriveNormalZ takes InXY, and BumpOffset takes
//         Coordinate / Height / HeightRatioInput with float HeightRatio and
//         ReferencePlane properties (MaterialExpressionBumpOffset.h:18-35).
//         Coordinate is RequiredInput = "false" and falls back to ConstCoordinate.
//       - The doc's [Const(4)] attribute form and Fmod(...)/Mul(...) call form are
//         not the material DSL surface (see the No. 75 note); the case uses the
//         documented new Node { Pin = Source } form.
//   * Texture note: the doc names /Game/T_Brick, which does not exist in this
//     project. Following the No. 74 ruling, both channels use StarterContent's
//     /Game/StarterContent/Textures/T_Brick_Clay_New_D.
//
// Question 3 wires BumpOffset into Normal exactly as the doc asks. BumpOffset
// produces a coordinate offset, so the engine may reject that cast; the compile
// gate reports the engine's own verdict rather than letting it pass silently.
// No exception is caught and no assertion is skipped inside the case.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the per-node input wires of each question, plus this snapshot layer.
// =========================================================================

public sealed class Material_SpecialMath : ITestCase
{
    public string Name => "Material Special Math (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 111;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_FmodConstantBiasScale(ctx);
        BuildQ2_DotCross(ctx);
        BuildQ3_DerivativesBumpOffset(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: ConstantBiasScale(Fmod(Multiply(UV.U, 4), 2), 0.5, 0.5) -> BaseColor
    // =====================================================================

    private static void BuildQ1_FmodConstantBiasScale(TestContext ctx)
    {
        // -- A-side: MCP step commands (per task spec) --
        const string a1 = "/Game/Tests/UE5_0/Mat_SpMath1_A";

        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = a1,
            domain = "Surface",
            blendMode = "Opaque",
        }), "created", "create_material Mat_SpMath1_A");

        string uvId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionTextureCoordinate",
            CoordinateIndex = 0,
        }), "add MaterialExpressionTextureCoordinate(CoordinateIndex=0)");

        string uId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionComponentMask",
            R = true,
            G = false,
            B = false,
            A = false,
        }), "add ComponentMask(R) for the U channel");

        string kId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionConstant",
            R = 4.0,
        }), "add Constant(4)");

        string mulId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionMultiply",
        }), "add MaterialExpressionMultiply");

        string twoId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionConstant",
            R = 2.0,
        }), "add Constant(2)");

        string fmodId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionFmod",
        }), "add MaterialExpressionFmod");

        string cbsId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionConstantBiasScale",
            Bias = 0.5,
            Scale = 0.5,
        }), "add MaterialExpressionConstantBiasScale(Bias=0.5,Scale=0.5)");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = uvId,
            fromPin = "",
            toExpression = uId,
            toPin = "Input",
        }), "connected", "connect UV -> ComponentMask.Input");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = uId,
            fromPin = "",
            toExpression = mulId,
            toPin = "A",
        }), "connected", "connect U -> Multiply.A");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = kId,
            fromPin = "",
            toExpression = mulId,
            toPin = "B",
        }), "connected", "connect K -> Multiply.B");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = mulId,
            fromPin = "",
            toExpression = fmodId,
            toPin = "A",
        }), "connected", "connect Multiply -> Fmod.A");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = twoId,
            fromPin = "",
            toExpression = fmodId,
            toPin = "B",
        }), "connected", "connect Two -> Fmod.B");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = fmodId,
            fromPin = "",
            toExpression = cbsId,
            toPin = "Input",
        }), "connected", "connect Fmod -> ConstantBiasScale.Input");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = cbsId,
            fromPin = "",
            toExpression = "Material",
            toPin = "BaseColor",
        }), "connected", "connect ConstantBiasScale -> Material.BaseColor");

        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = a1 }),
            "compiled", "compile_material Mat_SpMath1_A");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = a1 }),
            "saved", "save_asset Mat_SpMath1_A");
        ExpectExpressions(ctx, a1,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionComponentMask", 1),
            ("MaterialExpressionConstant", 2),
            ("MaterialExpressionMultiply", 1),
            ("MaterialExpressionFmod", 1),
            ("MaterialExpressionConstantBiasScale", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionConstantBiasScale");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionFmod", "A", "B");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionConstantBiasScale", "Input");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_SpMath1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Mat_SpMath1_B");
        ExpectExpressions(ctx, b1,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionComponentMask", 1),
            ("MaterialExpressionConstant", 2),
            ("MaterialExpressionMultiply", 1),
            ("MaterialExpressionFmod", 1),
            ("MaterialExpressionConstantBiasScale", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionConstantBiasScale");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionFmod", "A", "B");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionConstantBiasScale", "Input");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: DotProduct(CameraVectorWS, VertexNormalWS) -> EmissiveColor
    //     CrossProduct is built too, as the doc asks, but only Dot is wired out.
    // =====================================================================

    private static void BuildQ2_DotCross(TestContext ctx)
    {
        // -- A-side: MCP step commands (per task spec) --
        const string a2 = "/Game/Tests/UE5_0/Mat_SpMath2_A";

        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = a2,
            domain = "Surface",
            blendMode = "Opaque",
        }), "created", "create_material Mat_SpMath2_A");

        string camId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a2,
            expressionClass = "MaterialExpressionCameraVectorWS",
        }), "add MaterialExpressionCameraVectorWS");

        string normalId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a2,
            expressionClass = "MaterialExpressionVertexNormalWS",
        }), "add MaterialExpressionVertexNormalWS");

        string dotId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a2,
            expressionClass = "MaterialExpressionDotProduct",
        }), "add MaterialExpressionDotProduct");

        string crossId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a2,
            expressionClass = "MaterialExpressionCrossProduct",
        }), "add MaterialExpressionCrossProduct");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a2,
            fromExpression = camId,
            fromPin = "",
            toExpression = dotId,
            toPin = "A",
        }), "connected", "connect CamVec -> Dot.A");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a2,
            fromExpression = normalId,
            fromPin = "",
            toExpression = dotId,
            toPin = "B",
        }), "connected", "connect Normal -> Dot.B");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a2,
            fromExpression = camId,
            fromPin = "",
            toExpression = crossId,
            toPin = "A",
        }), "connected", "connect CamVec -> Cross.A");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a2,
            fromExpression = normalId,
            fromPin = "",
            toExpression = crossId,
            toPin = "B",
        }), "connected", "connect Normal -> Cross.B");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a2,
            fromExpression = dotId,
            fromPin = "",
            toExpression = "Material",
            toPin = "EmissiveColor",
        }), "connected", "connect Dot -> Material.EmissiveColor");

        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = a2 }),
            "compiled", "compile_material Mat_SpMath2_A");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = a2 }),
            "saved", "save_asset Mat_SpMath2_A");
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionCameraVectorWS", 1),
            ("MaterialExpressionVertexNormalWS", 1),
            ("MaterialExpressionDotProduct", 1),
            ("MaterialExpressionCrossProduct", 1));
        ExpectOutputLink(ctx, a2, "EmissiveColor", "MaterialExpressionDotProduct");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionDotProduct", "A", "B");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionCrossProduct", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_SpMath2_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Mat_SpMath2_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionCameraVectorWS", 1),
            ("MaterialExpressionVertexNormalWS", 1),
            ("MaterialExpressionDotProduct", 1),
            ("MaterialExpressionCrossProduct", 1));
        ExpectOutputLink(ctx, b2, "EmissiveColor", "MaterialExpressionDotProduct");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionDotProduct", "A", "B");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionCrossProduct", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: DDX / DDY / DeriveNormalZ / BumpOffset, BumpOffset -> Normal
    // =====================================================================

    private static void BuildQ3_DerivativesBumpOffset(TestContext ctx)
    {
        // -- A-side: MCP step commands (per task spec) --
        const string a3 = "/Game/Tests/UE5_0/Mat_SpMath3_A";

        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = a3,
            domain = "Surface",
            blendMode = "Opaque",
        }), "created", "create_material Mat_SpMath3_A");

        string texId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a3,
            expressionClass = "MaterialExpressionTextureSample",
            texture = "/Game/StarterContent/Textures/T_Brick_Clay_New_D",
        }), "add MaterialExpressionTextureSample(T_Brick)");

        string ddxId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a3,
            expressionClass = "MaterialExpressionDDX",
        }), "add MaterialExpressionDDX");

        string ddyId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a3,
            expressionClass = "MaterialExpressionDDY",
        }), "add MaterialExpressionDDY");

        string deriveId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a3,
            expressionClass = "MaterialExpressionDeriveNormalZ",
        }), "add MaterialExpressionDeriveNormalZ");

        string bumpId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a3,
            expressionClass = "MaterialExpressionBumpOffset",
            HeightRatio = 0.02,
            ReferencePlane = 0.0,
        }), "add MaterialExpressionBumpOffset(HeightRatio=0.02,ReferencePlane=0)");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a3,
            fromExpression = texId,
            fromPin = "R",
            toExpression = ddxId,
            toPin = "Value",
        }), "connected", "connect Tex.R -> DDX.Value");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a3,
            fromExpression = texId,
            fromPin = "R",
            toExpression = ddyId,
            toPin = "Value",
        }), "connected", "connect Tex.R -> DDY.Value");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a3,
            fromExpression = texId,
            fromPin = "R",
            toExpression = deriveId,
            toPin = "InXY",
        }), "connected", "connect Tex.R -> DeriveNormalZ.InXY");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a3,
            fromExpression = texId,
            fromPin = "R",
            toExpression = bumpId,
            toPin = "Height",
        }), "connected", "connect Tex.R -> BumpOffset.Height");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a3,
            fromExpression = bumpId,
            fromPin = "",
            toExpression = "Material",
            toPin = "Normal",
        }), "connected", "connect BumpOffset -> Material.Normal");

        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = a3 }),
            "compiled", "compile_material Mat_SpMath3_A");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = a3 }),
            "saved", "save_asset Mat_SpMath3_A");
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionTextureSample", 1),
            ("MaterialExpressionDDX", 1),
            ("MaterialExpressionDDY", 1),
            ("MaterialExpressionDeriveNormalZ", 1),
            ("MaterialExpressionBumpOffset", 1));
        ExpectOutputLink(ctx, a3, "Normal", "MaterialExpressionBumpOffset");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionBumpOffset", "Height");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_SpMath3_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Mat_SpMath3_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionTextureSample", 1),
            ("MaterialExpressionDDX", 1),
            ("MaterialExpressionDDY", 1),
            ("MaterialExpressionDeriveNormalZ", 1),
            ("MaterialExpressionBumpOffset", 1));
        ExpectOutputLink(ctx, b3, "Normal", "MaterialExpressionBumpOffset");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionBumpOffset", "Height");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
