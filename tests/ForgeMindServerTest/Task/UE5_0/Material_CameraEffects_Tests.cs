// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 120 - Material Camera And View Effects (UE 5.0)
//        - from the UE 5.0 material task doc "material - camera / view effects"
//
// UMaterialExpressionAtmosphericFogColor, UMaterialExpressionEyeAdaptationInverse,
// UMaterialExpressionSceneTexelSize, UMaterialExpressionViewProperty,
// UMaterialExpressionAppendVector (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for all five classes above, plus
//     AtmosphericLightColor and DepthOfFieldFunction named in the doc header.
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - AtmosphericFogColor declares one optional FExpressionInput WorldPosition
//         (MaterialExpressionAtmosphericFogColor.h:16-17); Compile passes
//         INDEX_NONE when it is unwired (MaterialExpressions.cpp:18257-18267).
//       - EyeAdaptationInverse declares LightValueInput / AlphaInput, both
//         RequiredInput = "false"; SceneTexelSize has no inputs at all.
//       - ViewProperty declares the enum property Property
//         (MaterialExpressionViewProperty.h:51-53) and no inputs. The doc's
//         "ViewSize" is not the enum literal (MEVP_ViewSize), but the bridge's
//         ResolveEnumValue tolerates the suffix form and resolves it.
//       - The doc's Append(T, V) call is not a DSL type; the engine class is
//         MaterialExpressionAppendVector with A / B inputs.
//       - Question 3's "view size" is a two-component value while SceneTexelSize is
//         also a two-component value, so AppendVector yields a four-component result
//         for BaseColor, exactly as the doc's illustrative note describes.
//   * Asset names Mat_FogCol1_* / Mat_Eye1_* / Mat_View1_* occur in no existing
//     case or baseline.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Questions 1 and 2 are a single node with no input at all, so their snapshot follows the
// output-link check; only question 3 has input wires to assert first. No snapshot in this case
// passes through the texture rule of ReadIrForSnapshot - none of its five classes is a
// TextureSample - so nothing here depends on how a texture is authored or wired.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the AppendVector input wires of question 3, plus this snapshot layer.
// =========================================================================

public sealed class Material_CameraEffects : ITestCase
{
    public string Name => "Material Camera And View Effects (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 120;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_AtmosphericFogColor(ctx);
        BuildQ2_EyeAdaptationInverse(ctx);
        BuildQ3_SceneTexelAndViewSize(ctx);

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
    // Q1: AtmosphericFogColor -> EmissiveColor
    // =====================================================================

    private static void BuildQ1_AtmosphericFogColor(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_FogCol1_A";
        Create(ctx, a1);
        string fog = Add(ctx, a1, "AtmosphericFogColor");

        Link(ctx, a1, fog, "Material", "EmissiveColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1, ("MaterialExpressionAtmosphericFogColor", 1));
        ExpectOutputLink(ctx, a1, "EmissiveColor", "MaterialExpressionAtmosphericFogColor");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_FogCol1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_FogCol1_B");
        ExpectExpressions(ctx, b1, ("MaterialExpressionAtmosphericFogColor", 1));
        ExpectOutputLink(ctx, b1, "EmissiveColor", "MaterialExpressionAtmosphericFogColor");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: EyeAdaptationInverse -> EmissiveColor
    // =====================================================================

    private static void BuildQ2_EyeAdaptationInverse(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_Eye1_A";
        Create(ctx, a2);
        string eye = Add(ctx, a2, "EyeAdaptationInverse");

        Link(ctx, a2, eye, "Material", "EmissiveColor");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2, ("MaterialExpressionEyeAdaptationInverse", 1));
        ExpectOutputLink(ctx, a2, "EmissiveColor", "MaterialExpressionEyeAdaptationInverse");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_Eye1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_Eye1_B");
        ExpectExpressions(ctx, b2, ("MaterialExpressionEyeAdaptationInverse", 1));
        ExpectOutputLink(ctx, b2, "EmissiveColor", "MaterialExpressionEyeAdaptationInverse");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: AppendVector(SceneTexelSize, ViewProperty(ViewSize)) -> BaseColor
    // =====================================================================

    private static void BuildQ3_SceneTexelAndViewSize(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_View1_A";
        Create(ctx, a3);
        string texel = Add(ctx, a3, "SceneTexelSize");
        string view = Add(ctx, a3, "ViewProperty", ("Property", "ViewSize"));
        string append = Add(ctx, a3, "AppendVector");

        Link(ctx, a3, texel, append, "A");
        Link(ctx, a3, view, append, "B");
        Link(ctx, a3, append, "Material", "BaseColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionSceneTexelSize", 1),
            ("MaterialExpressionViewProperty", 1),
            ("MaterialExpressionAppendVector", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionAppendVector");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionAppendVector", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_View1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_View1_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionSceneTexelSize", 1),
            ("MaterialExpressionViewProperty", 1),
            ("MaterialExpressionAppendVector", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionAppendVector");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionAppendVector", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
