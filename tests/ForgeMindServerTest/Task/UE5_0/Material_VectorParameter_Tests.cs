// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 121 - Material Vector Parameter (UE 5.0)
//        - from the UE 5.0 material task doc "material - vector parameter"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - vector parameter", which cannot be written in source)
//
// UMaterialExpressionVectorParameter, UMaterialExpressionLinearInterpolate,
// UMaterialExpressionAdd, UMaterialExpressionScalarParameter
// (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for the four classes above
//     (Add / LinearInterpolate / ScalarParameter are the shapes No. 78, No. 110 and
//     No. 118 already pin down; VectorParameter is the one this doc makes a subject).
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - UMaterialExpressionVectorParameter exposes R / G / B / A plus DefaultValue
//         (FLinearColor) and the parameter identity comes from ParameterName, which the
//         step command writes through name / defaultValue exactly as No. 114 does; the
//         four channels the doc's "Default = (1,0,0,1)" tuple stands for are the four
//         components of that color, so both channels carry them as one string.
//       - LinearInterpolate declares A / B / Alpha (MaterialExpressionLinearInterpolate.h),
//         matching the doc's Lerp(ColorA, ColorB, Blend).
//       - Add declares A / B (MaterialExpressionAdd.h); the doc's Add(A, B) is that pair.
//       - The doc's [VectorParam(...)] / [ScalarParam(...)] attribute forms and its
//         Lerp(...) / Add(...) call forms are not the material DSL surface (see the
//         No. 75 note); the case uses [Parameter("...", Vector|Float, Default = ...)]
//         and new Node { Pin = Source }.
//   * Asset names Mat_Vec1_* / Mat_Vec2_* / Mat_Vec3_* occur in no existing case or
//     baseline. The doc's own "Mat_Vec" stem is kept here; the vector-operations doc
//     (transcribed as No. 122) names its second question Mat_VecOp2_* precisely so the
//     two cases never ask for the same path.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph -
// which matters here because a parameter written through the step command's name / defaultValue
// arrives on the DSL side through parameters[] (the IR names them LinearColor and Scalar): the
// parity read is what says the two routes produced the same expression, not two look-alikes.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the per-node input wires of questions 2 and 3, plus this snapshot layer.
// =========================================================================

public sealed class Material_VectorParameter : ITestCase
{
    public string Name => "Material Vector Parameter (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 121;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_TintParameter(ctx);
        BuildQ2_LerpTwoColors(ctx);
        BuildQ3_AddTwoColors(ctx);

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

    private static void Link(TestContext ctx, string path, string from, string to, string pin)
        => StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path, fromExpression = from, fromPin = "", toExpression = to, toPin = pin,
        }), "connected", $"connect {from} -> {to}.{pin}");

    private static void Finish(TestContext ctx, string path)
    {
        StepOk(ctx, EditorCall(ctx, "compile_material", new { path }), "compiled", $"compile_material {path}");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path }), "saved", $"save_asset {path}");
    }

    private static string VectorParam(TestContext ctx, string path, string name, string rgba)
        => Add(ctx, path, "VectorParameter", ("name", name), ("defaultValue", rgba));

    // =====================================================================
    // Q1: VectorParameter(Tint = 1,0,0,1) -> BaseColor
    // =====================================================================

    private static void BuildQ1_TintParameter(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_Vec1_A";
        Create(ctx, a1);
        string tint = VectorParam(ctx, a1, "Tint", "1,0,0,1");

        Link(ctx, a1, tint, "Material", "BaseColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1, ("MaterialExpressionVectorParameter", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionVectorParameter");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_Vec1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_Vec1_B");
        ExpectExpressions(ctx, b1, ("MaterialExpressionVectorParameter", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionVectorParameter");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: LinearInterpolate(ColorA, ColorB, Blend) -> BaseColor
    // =====================================================================

    private static void BuildQ2_LerpTwoColors(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_Vec2_A";
        Create(ctx, a2);
        string colorA = VectorParam(ctx, a2, "ColorA", "1,0,0,1");
        string colorB = VectorParam(ctx, a2, "ColorB", "0,0,1,1");
        string blend = Add(ctx, a2, "ScalarParameter", ("name", "Blend"), ("defaultValue", 0.5));
        string lerp = Add(ctx, a2, "LinearInterpolate");

        Link(ctx, a2, colorA, lerp, "A");
        Link(ctx, a2, colorB, lerp, "B");
        Link(ctx, a2, blend, lerp, "Alpha");
        Link(ctx, a2, lerp, "Material", "BaseColor");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionVectorParameter", 2),
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionLinearInterpolate", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionLinearInterpolate");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionLinearInterpolate", "A", "B", "Alpha");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_Vec2_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_Vec2_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionVectorParameter", 2),
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionLinearInterpolate", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionLinearInterpolate");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionLinearInterpolate", "A", "B", "Alpha");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: Add(A = 0.2,0,0,1 / B = 0,0.2,0,1) -> EmissiveColor
    // =====================================================================

    private static void BuildQ3_AddTwoColors(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_Vec3_A";
        Create(ctx, a3);
        string paramA = VectorParam(ctx, a3, "A", "0.2,0,0,1");
        string paramB = VectorParam(ctx, a3, "B", "0,0.2,0,1");
        string add = Add(ctx, a3, "Add");

        Link(ctx, a3, paramA, add, "A");
        Link(ctx, a3, paramB, add, "B");
        Link(ctx, a3, add, "Material", "EmissiveColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionVectorParameter", 2),
            ("MaterialExpressionAdd", 1));
        ExpectOutputLink(ctx, a3, "EmissiveColor", "MaterialExpressionAdd");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionAdd", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_Vec3_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_Vec3_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionVectorParameter", 2),
            ("MaterialExpressionAdd", 1));
        ExpectOutputLink(ctx, b3, "EmissiveColor", "MaterialExpressionAdd");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionAdd", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
