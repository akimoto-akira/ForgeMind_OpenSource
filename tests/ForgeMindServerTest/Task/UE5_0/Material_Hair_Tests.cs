// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 115 - Material Hair (UE 5.0)
//        - from the UE 5.0 material task doc "material - hair"
//
// UMaterialExpressionHairAttributes, UMaterialExpressionHairColor
// (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for both classes above.
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - HairAttributes declares no property called "Channel". Its 14 named outputs
//         (U / V / Length / Radius / Seed / Tangent / Root UV / BaseColor / ... ) are
//         registered in MaterialExpressions.cpp:19322-19336 and Compile dispatches on
//         OutputIndex (19341-19393). A named output is read in the DSL as H.Tangent;
//         the bridge resolves that through TryResolveNamedOutputIndex, which matches
//         GetOutputs() case-insensitively. The doc's [HairAttributes(Channel = ...)]
//         attribute form therefore becomes the named-output form in question 3.
//       - HairAttributes::Compile has no shading-model guard and no hair-related
//         Errorf, so the doc's ShadingModel = Hair is kept as a setting rather than
//         a compile requirement. ShadingModel is a [MaterialSettings] key, not a
//         [Material] argument (the No. 95 case uses the same key for ClearCoat).
//       - HairColor declares Melanin / Redness / DyeColor as optional inputs
//         (MaterialExpressionHairColor.h:17-27); the doc asks for none of them.
//   * Asset names Mat_Hair1_* / Mat_Hair2_* / Mat_Hair3_* are this doc's own. The doc
//     "material - hair / strata / custom output" (transcribed as No. 116) names its
//     question 1 with the same pair; since No. 115 runs first and saves the asset, No. 116
//     would be refused by the create path that never clobbers an existing asset, so that
//     case now uses Mat_HairStrata1_* while this one keeps the doc's Mat_Hair1_*.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Here each question is a single expression wired straight to a root output, so the snapshot sits
// after the material-setting check - it also freezes the ShadingModel = Hair the two channels set.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the shading-model read-back, plus this snapshot layer.
// =========================================================================

public sealed class Material_Hair : ITestCase
{
    public string Name => "Material Hair (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 115;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_HairAttributes(ctx);
        BuildQ2_HairColor(ctx);
        BuildQ3_HairAttributesTangent(ctx);

        await Task.CompletedTask;
    }

    private static void CreateHair(TestContext ctx, string path)
        => StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path, domain = "Surface", blendMode = "Opaque", ShadingModel = "Hair",
        }), "created", $"create_material {path}");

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
    // Q1: HairAttributes -> BaseColor
    // =====================================================================

    private static void BuildQ1_HairAttributes(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_Hair1_A";
        CreateHair(ctx, a1);
        string hair = Add(ctx, a1, "HairAttributes");

        Link(ctx, a1, hair, "Material", "BaseColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1, ("MaterialExpressionHairAttributes", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionHairAttributes");
        ExpectMaterialSetting(ctx, a1, "ShadingModel", "Hair");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_Hair1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_Hair1_B");
        ExpectExpressions(ctx, b1, ("MaterialExpressionHairAttributes", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionHairAttributes");
        ExpectMaterialSetting(ctx, b1, "ShadingModel", "Hair");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: HairColor -> BaseColor
    // =====================================================================

    private static void BuildQ2_HairColor(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_Hair2_A";
        CreateHair(ctx, a2);
        string color = Add(ctx, a2, "HairColor");

        Link(ctx, a2, color, "Material", "BaseColor");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2, ("MaterialExpressionHairColor", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionHairColor");
        ExpectMaterialSetting(ctx, a2, "ShadingModel", "Hair");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_Hair2_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_Hair2_B");
        ExpectExpressions(ctx, b2, ("MaterialExpressionHairColor", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionHairColor");
        ExpectMaterialSetting(ctx, b2, "ShadingModel", "Hair");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: HairAttributes.Tangent -> Normal
    // =====================================================================

    private static void BuildQ3_HairAttributesTangent(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_Hair3_A";
        CreateHair(ctx, a3);
        string hair = Add(ctx, a3, "HairAttributes");

        Link(ctx, a3, hair, "Material", "Normal", "Tangent");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3, ("MaterialExpressionHairAttributes", 1));
        ExpectOutputLink(ctx, a3, "Normal", "MaterialExpressionHairAttributes");
        ExpectMaterialSetting(ctx, a3, "ShadingModel", "Hair");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_Hair3_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_Hair3_B");
        ExpectExpressions(ctx, b3, ("MaterialExpressionHairAttributes", 1));
        ExpectOutputLink(ctx, b3, "Normal", "MaterialExpressionHairAttributes");
        ExpectMaterialSetting(ctx, b3, "ShadingModel", "Hair");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
