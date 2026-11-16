// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 116 - Material Hair, Strata And Custom Output (UE 5.0)
//        - from the UE 5.0 material task doc "material - hair / strata / custom output"
//
// UMaterialExpressionHairAttributes, UMaterialExpressionPixelNormalWS,
// UMaterialExpressionClearCoatNormalCustomOutput (UE 5.0.3
// Materials/MaterialExpression*.h). The doc's question 2 also names
// UMaterialExpressionStrataBSDF; that question is dropped, see the record below.
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for HairAttributes / PixelNormalWS /
//     ClearCoatNormalCustomOutput / StrataBSDF. The doc's bare "Strata" has no class:
//     "class MaterialExpressionStrata" -> 0 matches. The engine file
//     MaterialExpressionStrata.h declares twelve UCLASSes, every one of them
//     Abstract and tagged // STRATA_DISABLED; the closest real name was
//     UMaterialExpressionStrataBSDF, the name question 2 used before it was dropped.
//   * ForgeMind.SpkTool "translate" on the B-side DSL blocks below -> 0 diagnostics
//     (verified for three blocks when question 2 was still in the case; two remain).
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - HairAttributes has 14 named outputs (MaterialExpressions.cpp:19322-19336);
//         the doc's "H.BaseColor" is output index 7, resolved by the bridge through
//         TryResolveNamedOutputIndex against GetOutputs().
//       - Every Strata UCLASS is Abstract, and CreateExpression refuses
//         CLASS_Abstract (ForgeMindMaterialOps.cpp:519-522) - a half-built instance
//         would abort the editor from a pure virtual call at compile time. UE 5.0.3
//         also disables the whole feature, so the doc's "Strata = true" setting has
//         no effect; the DSL surface names that setting Substrate, not Strata.
//       - The doc's CO.Input(N) member-call form is not the material DSL surface
//         (see the No. 75 note); the No. 95 case uses
//         new ClearCoatNormalCustomOutput { Input = N } and ShadingModel = ClearCoat,
//         so question 3 follows that engine-fact form.
//
// Question 2 dropped by user decision (run 20261113_2026 was the engine's verdict, not
// a code defect): it asked for a Strata node wired to MaterialAttributes, and UE 5.0.3
// cannot build one. Verified in the engine source of this version - all twelve
// UCLASSes of MaterialExpressionStrata.h carry Abstract, the twelve BSDF expressions in
// Materials/*.h are 12/12 abstract (zero concrete), and the feature is forced off:
// Renderer\Private\Strata\Strata.cpp:121 "return false;// STRATA_DISABLED
// CVarStrata.GetValueOnAnyThread() > 0". Concrete BSDF expressions arrive only in
// 5.1.1 (16 of 17 non-abstract), renamed to Substrate in 5.3.2, so the doc's "UE
// version: 5.0" label on question 2 is wrong by one minor version - reported to the doc
// owner, the task doc itself was left unmodified by user decision.
//
// Nothing was substituted and no assertion was weakened in place of question 2: the
// bridge refusing CLASS_Abstract in its single construction funnel
// (ForgeMindMaterialOps.cpp:519-522) is the fix for a real session kill - adding the
// abstract base CustomOutput in No. 95's third question aborted the editor from a pure
// virtual call at compile time (run 20261029_1910). The doc's "Strata = true" setting is
// also not the DSL surface, which names that setting Substrate.
//
// Consequence to keep in mind: the doc's question 2 is now covered by no case in this
// version, and the doc numbering here stays 1 / 3 so the remaining questions still map
// onto the doc. Under the collaboration spec the capability itself belongs to a 5.1+ test
// set; this group has only one engine project, so moving the question is not possible yet.
//
// Asset naming: question 1 of the source doc reuses the asset names that the "material -
// hair" doc (transcribed as No. 115) also gives its question 1. Two cases cannot create the
// same path in one run - No. 115 runs first and saves the asset, so this case's
// create_material would be refused by the single "new asset location" entry point, which
// never clobbers an existing asset. The names were kept per-case instead: No. 115 keeps
// Mat_Hair1_*, this case uses Mat_HairStrata1_* (its own doc's topic prefix), matching the
// Mat_CCNormal_* pattern used by question 3 below.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Two questions remain here (question 2 was dropped by user decision), so six reads in total.
// Question 3 also freezes the ShadingModel = ClearCoat the material settings carry in the IR.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the custom output's input wire and shading-model read-back of question 3, plus
// this snapshot layer.
// =========================================================================

public sealed class Material_HairStrata : ITestCase
{
    public string Name => "Material Hair, Strata And Custom Output (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 116;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_HairAttributesBaseColor(ctx);
        BuildQ3_ClearCoatNormalCustomOutput(ctx);

        await Task.CompletedTask;
    }

    private static void Create(TestContext ctx, string path, string? shadingModel = null)
    {
        if (shadingModel is null)
        {
            StepOk(ctx, EditorCall(ctx, "create_material", new
            {
                path, domain = "Surface", blendMode = "Opaque",
            }), "created", $"create_material {path}");
        }
        else
        {
            StepOk(ctx, EditorCall(ctx, "create_material", new
            {
                path, domain = "Surface", blendMode = "Opaque", ShadingModel = shadingModel,
            }), "created", $"create_material {path}");
        }
    }

    private static string Add(TestContext ctx, string path, string type)
        => ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path,
            expressionClass = "MaterialExpression" + type,
        }), $"add {type} to {path}");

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

    // =====================================================================
    // Q1: HairAttributes.BaseColor -> BaseColor
    // =====================================================================

    private static void BuildQ1_HairAttributesBaseColor(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_HairStrata1_A";
        Create(ctx, a1);
        string hair = Add(ctx, a1, "HairAttributes");

        Link(ctx, a1, hair, "Material", "BaseColor", "BaseColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1, ("MaterialExpressionHairAttributes", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionHairAttributes");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_HairStrata1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_HairStrata1_B");
        ExpectExpressions(ctx, b1, ("MaterialExpressionHairAttributes", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionHairAttributes");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: PixelNormalWS -> ClearCoatNormalCustomOutput.Input
    // =====================================================================

    private static void BuildQ3_ClearCoatNormalCustomOutput(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_CCNormal_A";
        Create(ctx, a3, "ClearCoat");
        string normal = Add(ctx, a3, "PixelNormalWS");
        string output = Add(ctx, a3, "ClearCoatNormalCustomOutput");

        Link(ctx, a3, normal, output, "Input");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionPixelNormalWS", 1),
            ("MaterialExpressionClearCoatNormalCustomOutput", 1));
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionClearCoatNormalCustomOutput", "Input");
        ExpectMaterialSetting(ctx, a3, "ShadingModel", "ClearCoat");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_CCNormal_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_CCNormal_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionPixelNormalWS", 1),
            ("MaterialExpressionClearCoatNormalCustomOutput", 1));
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionClearCoatNormalCustomOutput", "Input");
        ExpectMaterialSetting(ctx, b3, "ShadingModel", "ClearCoat");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
