// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 122 - Material Vector Operations (UE 5.0)
//        - from the UE 5.0 material task doc "material - vector operations"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - vector arithmetic", which cannot be written in source)
//
// UMaterialExpressionDotProduct, UMaterialExpressionCrossProduct,
// UMaterialExpressionNormalize, UMaterialExpressionAppendVector,
// UMaterialExpressionPixelNormalWS, UMaterialExpressionVectorParameter,
// UMaterialExpressionScalarParameter, UMaterialExpressionComponentMask
// (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for the four classes the doc names as its
//     subject (DotProduct / CrossProduct / Normalize / AppendVector); the supporting four
//     are the shapes No. 111, No. 114 and No. 116 already verified.
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - DotProduct and CrossProduct each declare A and B (MaterialExpressionDotProduct.h,
//         MaterialExpressionCrossProduct.h); the doc's Dot(N, LightDir) / Cross(A, B) are
//         those pairs.
//       - Normalize's single input is named VectorInput, not Input
//         (MaterialExpressionNormalize.h) - the pin this case wires and asserts.
//       - AppendVector declares A and B; FHLSLMaterialTranslator::AppendVector adds the two
//         component counts into MaterialFloatN, so two scalars make a float2.
//       - Questions 1 and 2 feed vector operands that the doc hands over as VectorParameter
//         (a float4). dot() and cross() in HLSL are three-component operations, so each
//         float4 parameter is masked to R,G,B by a ComponentMask before it reaches the
//         operator - the same narrow-to-3 that No. 111 gets for free from CameraVectorWS /
//         VertexNormalWS. Nothing here relies on a coercion the engine would refuse: a
//         larger-into-smaller cast errors (FHLSLMaterialTranslator::CastValue), which is the
//         lesson No. 117 recorded from the opposite direction.
//       - Question 3 ends in a float2 on BaseColor. That direction is accepted - No. 114
//         question 2 already compiles exactly this shape (an R,G mask of an AppendVector into
//         BaseColor) and is a case the user has eyeballed.
//       - The doc's [VectorParam] / [PixelNormalWS] / [ComponentMask] attribute forms and its
//         Dot(...) / Cross(...) / Normalize(...) / Append(...) call forms are not the material
//         DSL surface (see the No. 75 note); the case uses [Parameter("...", Vector, ...)] and
//         new Node { Pin = Source }.
//   * Asset names Mat_Dot1_* / Mat_VecOp2_* / Mat_Append_* occur in no existing case or
//     baseline.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// In this case the snapshot layer is the only check that sees the whole float4-to-float3 narrowing
// recorded above: it freezes the ComponentMask nodes and the fact that DotProduct's and
// CrossProduct's operands arrive through them, so a later edit that drops one mask in favour of a
// direct parameter wire - the shape the doc literally writes - fails here instead of surfacing only
// afterwards as an engine cast error.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the per-node input wires of each question, plus this snapshot layer.
// =========================================================================

public sealed class Material_VectorOperations : ITestCase
{
    public string Name => "Material Vector Operations (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 122;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_DotNormalAndLight(ctx);
        BuildQ2_CrossThenNormalize(ctx);
        BuildQ3_AppendTwoScalars(ctx);

        await Task.CompletedTask;
    }

    private static void Create(TestContext ctx, string path)
        => StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path, domain = "Surface", blendMode = "Opaque",
        }), "created", $"create_material {path}");

    private static string Add(TestContext ctx, string path, string type, params (string Key, object Value)[] props)
    {
        var payload = new Dictionary<string, object>
        {
            ["path"] = path,
            ["expressionClass"] = "MaterialExpression" + type,
        };
        foreach (var p in props) payload[p.Key] = p.Value;
        return ExpressionId(ctx, EditorCall(ctx, "add_material_expression", payload),
            $"add {type} to {path}");
    }

    private static void Link(TestContext ctx, string path, string from, string to, string pin, string fromPin = "")
        => StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path, fromExpression = from, fromPin, toExpression = to, toPin = pin,
        }), "connected", $"connect {from}.{fromPin} -> {to}.{pin}");

    private static void Finish(TestContext ctx, string path)
    {
        StepOk(ctx, EditorCall(ctx, "compile_material", new { path }), "compiled", $"compile_material {path}");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path }), "saved", $"save_asset {path}");
    }

    private static string VectorParamRgb(TestContext ctx, string path, string name, string rgba)
    {
        string param = Add(ctx, path, "VectorParameter", ("name", name), ("defaultValue", rgba));
        string mask = Add(ctx, path, "ComponentMask", ("r", true), ("g", true), ("b", true), ("a", false));
        Link(ctx, path, param, mask, "Input");
        return mask;
    }

    // =====================================================================
    // Q1: Dot(PixelNormalWS, LightDir) -> EmissiveColor
    // =====================================================================

    private static void BuildQ1_DotNormalAndLight(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_Dot1_A";
        Create(ctx, a1);
        string normal = Add(ctx, a1, "PixelNormalWS");
        string light = VectorParamRgb(ctx, a1, "LightDir", "0,0,1,0");
        string dot = Add(ctx, a1, "DotProduct");

        Link(ctx, a1, normal, dot, "A");
        Link(ctx, a1, light, dot, "B");
        Link(ctx, a1, dot, "Material", "EmissiveColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1,
            ("MaterialExpressionPixelNormalWS", 1),
            ("MaterialExpressionVectorParameter", 1),
            ("MaterialExpressionComponentMask", 1),
            ("MaterialExpressionDotProduct", 1));
        ExpectOutputLink(ctx, a1, "EmissiveColor", "MaterialExpressionDotProduct");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionDotProduct", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_Dot1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_Dot1_B");
        ExpectExpressions(ctx, b1,
            ("MaterialExpressionPixelNormalWS", 1),
            ("MaterialExpressionVectorParameter", 1),
            ("MaterialExpressionComponentMask", 1),
            ("MaterialExpressionDotProduct", 1));
        ExpectOutputLink(ctx, b1, "EmissiveColor", "MaterialExpressionDotProduct");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionDotProduct", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: Normalize(Cross(A, B)) -> BaseColor
    // =====================================================================

    private static void BuildQ2_CrossThenNormalize(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_VecOp2_A";
        Create(ctx, a2);
        string vecA = VectorParamRgb(ctx, a2, "A", "1,0,0,0");
        string vecB = VectorParamRgb(ctx, a2, "B", "0,1,0,0");
        string cross = Add(ctx, a2, "CrossProduct");
        string norm = Add(ctx, a2, "Normalize");

        Link(ctx, a2, vecA, cross, "A");
        Link(ctx, a2, vecB, cross, "B");
        Link(ctx, a2, cross, norm, "VectorInput");
        Link(ctx, a2, norm, "Material", "BaseColor");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionVectorParameter", 2),
            ("MaterialExpressionComponentMask", 2),
            ("MaterialExpressionCrossProduct", 1),
            ("MaterialExpressionNormalize", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionNormalize");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionCrossProduct", "A", "B");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionNormalize", "VectorInput");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_VecOp2_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_VecOp2_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionVectorParameter", 2),
            ("MaterialExpressionComponentMask", 2),
            ("MaterialExpressionCrossProduct", 1),
            ("MaterialExpressionNormalize", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionNormalize");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionCrossProduct", "A", "B");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionNormalize", "VectorInput");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: ComponentMask(R,G) of Append(X, Y) -> BaseColor
    // =====================================================================

    private static void BuildQ3_AppendTwoScalars(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_Append_A";
        Create(ctx, a3);
        string x = Add(ctx, a3, "ScalarParameter", ("name", "X"), ("defaultValue", 0.5));
        string y = Add(ctx, a3, "ScalarParameter", ("name", "Y"), ("defaultValue", 0.5));
        string append = Add(ctx, a3, "AppendVector");
        string rg = Add(ctx, a3, "ComponentMask", ("r", true), ("g", true), ("b", false), ("a", false));

        Link(ctx, a3, x, append, "A");
        Link(ctx, a3, y, append, "B");
        Link(ctx, a3, append, rg, "Input");
        Link(ctx, a3, rg, "Material", "BaseColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionScalarParameter", 2),
            ("MaterialExpressionAppendVector", 1),
            ("MaterialExpressionComponentMask", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionComponentMask");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionAppendVector", "A", "B");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionComponentMask", "Input");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_Append_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_Append_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionScalarParameter", 2),
            ("MaterialExpressionAppendVector", 1),
            ("MaterialExpressionComponentMask", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionComponentMask");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionAppendVector", "A", "B");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionComponentMask", "Input");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
