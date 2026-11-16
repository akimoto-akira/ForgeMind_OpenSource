// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 113 - Material Replace Switch Extra (UE 5.0)
//        - from the UE 5.0 material task doc "material - replace / switch supplement"
//
// UMaterialExpressionFeatureLevelSwitch, UMaterialExpressionMaterialProxyReplace,
// UMaterialExpressionConstant3Vector (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for all three classes. No. 97 left
//     FeatureLevelSwitch unimplemented; this case is its first transcription.
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - FeatureLevelSwitch declares FExpressionInput Default plus a dynamic
//         Inputs[ERHIFeatureLevel::Num] array (MaterialExpressionFeatureLevelSwitch.h:17-24).
//         GetInputs / GetInputName (MaterialExpressions.cpp:8824-8858) name those pins
//         Default / ES2 / ES3_1 / SM4_REMOVED / SM5 / SM6, and the bridge's
//         GetExpressionInput resolves dynamic pins by that name. The doc's SM5,
//         ES3_1 and ES2 are real pin names, not invented ones.
//       - Compile refuses the node when Default is unwired ("Feature Level switch
//         missing default input", MaterialExpressions.cpp:8806-8809), so every
//         question wires Default too - the same engine-fact addition No. 85 makes.
//       - MaterialProxyReplace declares Realtime / MaterialProxy, not the doc's
//         "Default / MaterialProxyOverride" (MaterialExpressionMaterialProxyReplace.h:17-21).
//       - The doc's [Const3(...)] attribute form and FeatureLevelSwitch(...) call form
//         are not the material DSL surface (see the No. 75 note); the case uses
//         new Constant3Vector(...) and new Node { Pin = Source }.
//   * Asset names Mat_FLS1_* / Mat_MPR1_* / Mat_FLS2_* occur in no existing case
//     or baseline.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the per-node input wires of each question, plus this snapshot layer.
// =========================================================================

public sealed class Material_ReplaceSwitchExtra : ITestCase
{
    public string Name => "Material Replace Switch Extra (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 113;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_FeatureLevelTwoBranches(ctx);
        BuildQ2_MaterialProxyReplace(ctx);
        BuildQ3_FeatureLevelThreeBranches(ctx);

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

    private static string Color(TestContext ctx, string path, string constant)
        => Add(ctx, path, "Constant3Vector", ("constant", constant));

    // =====================================================================
    // Q1: FeatureLevelSwitch(Default/SM5=Red, ES3_1=Blue) -> BaseColor
    // =====================================================================

    private static void BuildQ1_FeatureLevelTwoBranches(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_FLS1_A";
        Create(ctx, a1);
        string red = Color(ctx, a1, "(R=1,G=0,B=0)");
        string blue = Color(ctx, a1, "(R=0,G=0,B=1)");
        string fls = Add(ctx, a1, "FeatureLevelSwitch");

        Link(ctx, a1, red, fls, "Default");
        Link(ctx, a1, red, fls, "SM5");
        Link(ctx, a1, blue, fls, "ES3_1");
        Link(ctx, a1, fls, "Material", "BaseColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionFeatureLevelSwitch", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionFeatureLevelSwitch");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionFeatureLevelSwitch", "Default", "SM5", "ES3_1");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_FLS1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_FLS1_B");
        ExpectExpressions(ctx, b1,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionFeatureLevelSwitch", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionFeatureLevelSwitch");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionFeatureLevelSwitch", "Default", "SM5", "ES3_1");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: MaterialProxyReplace(Realtime=Yellow, MaterialProxy=Cyan) -> BaseColor
    // =====================================================================

    private static void BuildQ2_MaterialProxyReplace(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_MPR1_A";
        Create(ctx, a2);
        string def = Color(ctx, a2, "(R=1,G=1,B=0)");
        string proxy = Color(ctx, a2, "(R=0,G=1,B=1)");
        string mpr = Add(ctx, a2, "MaterialProxyReplace");

        Link(ctx, a2, def, mpr, "Realtime");
        Link(ctx, a2, proxy, mpr, "MaterialProxy");
        Link(ctx, a2, mpr, "Material", "BaseColor");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionMaterialProxyReplace", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionMaterialProxyReplace");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionMaterialProxyReplace", "Realtime", "MaterialProxy");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_MPR1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_MPR1_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionMaterialProxyReplace", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionMaterialProxyReplace");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionMaterialProxyReplace", "Realtime", "MaterialProxy");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: FeatureLevelSwitch(Default/SM5=A, ES3_1=B, ES2=C) -> EmissiveColor
    // =====================================================================

    private static void BuildQ3_FeatureLevelThreeBranches(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_FLS2_A";
        Create(ctx, a3);
        string ca = Color(ctx, a3, "(R=1,G=0,B=0)");
        string cb = Color(ctx, a3, "(R=0,G=1,B=0)");
        string cc = Color(ctx, a3, "(R=0,G=0,B=1)");
        string fls = Add(ctx, a3, "FeatureLevelSwitch");

        Link(ctx, a3, ca, fls, "Default");
        Link(ctx, a3, ca, fls, "SM5");
        Link(ctx, a3, cb, fls, "ES3_1");
        Link(ctx, a3, cc, fls, "ES2");
        Link(ctx, a3, fls, "Material", "EmissiveColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionConstant3Vector", 3),
            ("MaterialExpressionFeatureLevelSwitch", 1));
        ExpectOutputLink(ctx, a3, "EmissiveColor", "MaterialExpressionFeatureLevelSwitch");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionFeatureLevelSwitch", "Default", "SM5", "ES3_1", "ES2");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_FLS2_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_FLS2_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionConstant3Vector", 3),
            ("MaterialExpressionFeatureLevelSwitch", 1));
        ExpectOutputLink(ctx, b3, "EmissiveColor", "MaterialExpressionFeatureLevelSwitch");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionFeatureLevelSwitch", "Default", "SM5", "ES3_1", "ES2");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
