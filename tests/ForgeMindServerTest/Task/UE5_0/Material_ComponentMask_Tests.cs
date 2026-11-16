// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 114 - Material Component Mask (UE 5.0)
//        - from the UE 5.0 material task doc "material - channel mask"
//
// UMaterialExpressionComponentMask, UMaterialExpressionAppendVector,
// UMaterialExpressionTextureSample, UMaterialExpressionVectorParameter
// (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for all four classes above.
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - ComponentMask declares FExpressionInput Input and uint32 R / G / B / A
//         bit flags (MaterialExpressionComponentMask.h). The A side writes them as
//         lowercase r/g/b/a properties, the form No. 75 already compiles.
//       - The doc's "Append(...)" call is not a DSL type; the engine class is
//         MaterialExpressionAppendVector with A / B inputs.
//       - The doc's Mask.Input(Tex) member-call form is not the material DSL
//         surface (see the No. 75 note); the case uses new ComponentMask { Input = ... }.
//       - VectorParameter's step-command keys are name / defaultValue, the form
//         No. 88 uses; the DSL side is [Parameter("Col", Vector, Default = "...")].
//   * Texture note: the doc names /Game/T_Noise and /Game/T_Brick, neither of which
//     exists. Following the No. 74 ruling, both channels use StarterContent's
//     T_Perlin_Noise_M and T_Brick_Clay_New_D.
//   * Asset names Mat_Mask1_* / Mat_Mask2_* / Mat_Mask3_* occur in no existing
//     case or baseline.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the per-node input wires of each question, plus this snapshot layer.
// =========================================================================

public sealed class Material_ComponentMask : ITestCase
{
    public string Name => "Material Component Mask (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 114;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_SingleChannel(ctx);
        BuildQ2_ReassembleChannels(ctx);
        BuildQ3_DropAlpha(ctx);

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

    private static string Mask(TestContext ctx, string path, bool r, bool g, bool b, bool a)
        => Add(ctx, path, "ComponentMask", ("r", r), ("g", g), ("b", b), ("a", a));

    private static string Texture(TestContext ctx, string path, string asset)
        => Add(ctx, path, "TextureSample", ("texture", asset));

    // =====================================================================
    // Q1: ComponentMask(R) of a texture sample -> BaseColor
    // =====================================================================

    private static void BuildQ1_SingleChannel(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_Mask1_A";
        Create(ctx, a1);
        string tex = Texture(ctx, a1, "/Game/StarterContent/Textures/T_Perlin_Noise_M");
        string mask = Mask(ctx, a1, true, false, false, false);

        Link(ctx, a1, tex, mask, "Input");
        Link(ctx, a1, mask, "Material", "BaseColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1,
            ("MaterialExpressionTextureSample", 1),
            ("MaterialExpressionComponentMask", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionComponentMask");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionComponentMask", "Input");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_Mask1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_Mask1_B");
        ExpectExpressions(ctx, b1,
            ("MaterialExpressionTextureSample", 1),
            ("MaterialExpressionComponentMask", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionComponentMask");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionComponentMask", "Input");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: ComponentMask(Col.R) + ComponentMask(Col.B) -> AppendVector -> RG mask
    // =====================================================================

    private static void BuildQ2_ReassembleChannels(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_Mask2_A";
        Create(ctx, a2);
        string col = Add(ctx, a2, "VectorParameter", ("name", "Col"), ("defaultValue", "0.1,0.2,0.3,1"));
        string maskR = Mask(ctx, a2, true, false, false, false);
        string maskB = Mask(ctx, a2, false, false, true, false);
        string append = Add(ctx, a2, "AppendVector");
        string maskRG = Mask(ctx, a2, true, true, false, false);

        Link(ctx, a2, col, maskR, "Input");
        Link(ctx, a2, col, maskB, "Input");
        Link(ctx, a2, maskR, append, "A");
        Link(ctx, a2, maskB, append, "B");
        Link(ctx, a2, append, maskRG, "Input");
        Link(ctx, a2, maskRG, "Material", "BaseColor");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionVectorParameter", 1),
            ("MaterialExpressionComponentMask", 3),
            ("MaterialExpressionAppendVector", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionComponentMask");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionAppendVector", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_Mask2_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_Mask2_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionVectorParameter", 1),
            ("MaterialExpressionComponentMask", 3),
            ("MaterialExpressionAppendVector", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionComponentMask");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionAppendVector", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: ComponentMask(R,G,B; A=false) -> BaseColor
    // =====================================================================

    private static void BuildQ3_DropAlpha(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_Mask3_A";
        Create(ctx, a3);
        string tex = Texture(ctx, a3, "/Game/StarterContent/Textures/T_Brick_Clay_New_D");
        string mask = Mask(ctx, a3, true, true, true, false);

        Link(ctx, a3, tex, mask, "Input");
        Link(ctx, a3, mask, "Material", "BaseColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionTextureSample", 1),
            ("MaterialExpressionComponentMask", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionComponentMask");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionComponentMask", "Input");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_Mask3_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_Mask3_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionTextureSample", 1),
            ("MaterialExpressionComponentMask", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionComponentMask");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionComponentMask", "Input");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
