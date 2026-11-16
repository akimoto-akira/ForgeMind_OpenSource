// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 126 - Material Custom HLSL (UE 5.0)
//        - from the UE 5.0 material task doc "material - custom HLSL"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - custom", which cannot be written in source)
//
// UMaterialExpressionCustom, UMaterialExpressionTime,
// UMaterialExpressionScalarParameter (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for Custom, Time and ScalarParameter.
//   * ForgeMind.SpkTool "translate" on the two B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - A Custom node's arguments are FCustomInput rows addressed by their InputName, not
//         static UPROPERTY members: the bridge resolves a requested name against the rows and
//         creates one when it is missing (ForgeMindMaterialOps.cpp, the Custom pin rules),
//         which is what No. 90 question 3 pins down with its "Input0". The doc's argument names
//         are therefore used as the row labels the HLSL body refers to - "Time" in question 1,
//         "A" and "B" in question 2 - and the code text names them literally, since an argument
//         the code never mentions is an argument the compiler drops.
//       - The doc's "OutputType = CMOT_Float" is not an authored literal: the enum cell is
//         CMOT_Float1, and both channels write the bare suffix form "Float1" that
//         ResolveEnumValue accepts (the same form No. 90 uses).
//       - The doc's Q1 body "return sin(Time);" needs a float, so the Time argument is fed by
//         UMaterialExpressionTime (1 match in the index) rather than left dangling; the doc's
//         Q2 body gets the two ScalarParameters it asks for.
//       - The doc's [Custom(Code = ..., Inputs = { A, B })] attribute form is not the material
//         DSL surface (see the No. 75 note); the case uses new Custom { Code = ...,
//         OutputType = "Float1", <argument label> = Source }, the form No. 90 verified.
//
// Question 3 dropped, with the engine evidence rather than a substitute: UMaterialExpressionCustomOutput
// is declared UCLASS(abstract,...) and its GetFunctionName() is PURE_VIRTUAL
// (MaterialExpressionCustomOutput.h:14-22), so the single construction funnel refuses it exactly as it
// refuses every other abstract expression (ForgeMindMaterialOps.cpp) - and that refusal is the fix for a
// real session kill: adding the base CustomOutput node aborted the editor from a pure virtual call at
// compile time (run 20261029_1910, recorded by No. 95 and No. 116). UE 5.0.3 carries one concrete subclass
// of it, UMaterialExpressionRuntimeVirtualTextureOutput, which is the subject of the RVT doc (No. 128) and
// is not substituted here. The doc's pairing requirement (its header asks for the Custom node to be paired
// with a matching CustomOutput node) therefore has no buildable form in this engine version; turning
// question 3 into a real question needs either a concrete custom-output expression of the project's own or
// the 5.1+ surface - a decision for the doc's owner, not something to fake with a placeholder node.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. Two questions survive here (question 3 was
// dropped, see above), so six reads in total.
// For this case the snapshot is the load-bearing check rather than a formality: the graph-level read
// emits a Custom node's authored code and outputType (ForgeMindIR_Material.cpp,
// CollectExpressionProperties), so the HLSL body itself is inside the baseline. Every other check in
// this file counts nodes and verifies that the argument rows are fed - none of them can see the text
// the node compiles, so a body edited on one channel only, or one that drifts between channels while
// the wires stay identical, passes all of them and fails here. The same holds for the argument labels:
// they come back as the node's inputs, so a renamed FCustomInput row shows up too.
// =========================================================================

public sealed class Material_CustomHlsl : ITestCase
{
    public string Name => "Material Custom HLSL (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 126;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_CustomSingleOutput(ctx);
        BuildQ2_CustomTwoArguments(ctx);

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

    // =====================================================================
    // Q1: Custom(return sin(Time);), Time argument from MaterialExpressionTime
    //     -> EmissiveColor
    // =====================================================================

    private static void BuildQ1_CustomSingleOutput(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_Custom1_A";
        Create(ctx, a1);
        string time = Add(ctx, a1, "Time");
        string custom = Add(ctx, a1, "Custom",
            ("Code", "return sin(Time);"), ("OutputType", "Float1"));

        Link(ctx, a1, time, custom, "Time");
        Link(ctx, a1, custom, "Material", "EmissiveColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1,
            ("MaterialExpressionTime", 1),
            ("MaterialExpressionCustom", 1));
        ExpectOutputLink(ctx, a1, "EmissiveColor", "MaterialExpressionCustom");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionCustom", "Time");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_Custom1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_Custom1_B");
        ExpectExpressions(ctx, b1,
            ("MaterialExpressionTime", 1),
            ("MaterialExpressionCustom", 1));
        ExpectOutputLink(ctx, b1, "EmissiveColor", "MaterialExpressionCustom");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionCustom", "Time");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: Custom(return A*2 + B;), arguments from two ScalarParameters
    //     -> Roughness
    // =====================================================================

    private static void BuildQ2_CustomTwoArguments(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_Custom2_A";
        Create(ctx, a2);
        string paramA = Add(ctx, a2, "ScalarParameter", ("name", "A"), ("defaultValue", 0.5));
        string paramB = Add(ctx, a2, "ScalarParameter", ("name", "B"), ("defaultValue", 0.3));
        string custom = Add(ctx, a2, "Custom",
            ("Code", "return A*2 + B;"), ("OutputType", "Float1"));

        Link(ctx, a2, paramA, custom, "A");
        Link(ctx, a2, paramB, custom, "B");
        Link(ctx, a2, custom, "Material", "Roughness");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionScalarParameter", 2),
            ("MaterialExpressionCustom", 1));
        ExpectOutputLink(ctx, a2, "Roughness", "MaterialExpressionCustom");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionCustom", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_Custom2_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_Custom2_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionScalarParameter", 2),
            ("MaterialExpressionCustom", 1));
        ExpectOutputLink(ctx, b2, "Roughness", "MaterialExpressionCustom");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionCustom", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }
}
