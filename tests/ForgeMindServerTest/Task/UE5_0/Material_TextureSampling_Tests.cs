// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 118 - Material Texture Sampling (UE 5.0)
//        - from the UE 5.0 material task doc "material - texture sampling"
//
// UMaterialExpressionTextureSample, UMaterialExpressionComponentMask,
// UMaterialExpressionScalarParameter, UMaterialExpressionMultiply,
// UMaterialExpressionLinearInterpolate (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for all five classes above.
//   * ForgeMind.SpkTool "translate" on the four B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - TextureSample declares Coordinates (optional), TextureObject (optional)
//         and the named outputs RGB / R / G / B / A / RGBA
//         (MaterialExpressionTextureSample.h). The DSL's RGBA resolves to output
//         index 5, not a channel swizzle.
//       - The doc's "Mul(...)" / "Lerp(...)" call forms are not the material DSL
//         surface (see the No. 75 note); the engine class names are Multiply and
//         LinearInterpolate, used with new Node { Pin = Source }.
//       - Mask.Input(Tex.R) is likewise not a DSL member call; question 2 uses
//         new ComponentMask { ..., Input = Tex.R }.
//       - ScalarParameter's step keys are name / defaultValue, the DSL side is
//         [Parameter("...", Float, Default = ...)].
//   * Texture note: the doc names /Game/T_Brick, /Game/T_Noise, /Game/T_Rock and
//     /Game/T_Grass, none of which exists. Following the No. 74 ruling, both
//     channels use StarterContent's T_Brick_Clay_New_D, T_Perlin_Noise_M,
//     T_Rock_Basalt_D and T_Ground_Grass_D.
//   * Asset names Mat_Tex1_* / Mat_Tex2_* / Mat_Tex3_* / Mat_Tex4_* occur in no
//     existing case or baseline.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Question 1 is a single node with no input wire, so its snapshot follows the output-link check
// instead of an input-wire one. Reading a snapshot also runs the texture rule of ReadIrForSnapshot:
// every TextureSample that reports a texture key must hold a resolved reference - which is what
// freezes the four StarterContent substitutions recorded above, two of them in question 4.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the per-node input wires where a question has them, plus this snapshot layer.
// =========================================================================

public sealed class Material_TextureSampling : ITestCase
{
    public string Name => "Material Texture Sampling (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 118;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_SingleSample(ctx);
        BuildQ2_MaskedChannel(ctx);
        BuildQ3_Brightness(ctx);
        BuildQ4_TwoTextureLerp(ctx);

        await Task.CompletedTask;
    }

    private const string Brick = "/Game/StarterContent/Textures/T_Brick_Clay_New_D";
    private const string Noise = "/Game/StarterContent/Textures/T_Perlin_Noise_M";
    private const string Rock = "/Game/StarterContent/Textures/T_Rock_Basalt_D";
    private const string Grass = "/Game/StarterContent/Textures/T_Ground_Grass_D";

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

    private static string Sample(TestContext ctx, string path, string asset)
        => Add(ctx, path, "TextureSample", ("texture", asset));

    // =====================================================================
    // Q1: TextureSample.RGBA -> BaseColor
    // =====================================================================

    private static void BuildQ1_SingleSample(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_Tex1_A";
        Create(ctx, a1);
        string tex = Sample(ctx, a1, Brick);

        Link(ctx, a1, tex, "Material", "BaseColor", "RGBA");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1, ("MaterialExpressionTextureSample", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionTextureSample");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_Tex1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_Tex1_B");
        ExpectExpressions(ctx, b1, ("MaterialExpressionTextureSample", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionTextureSample");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: ComponentMask(R,G,B; A=false) of Tex.R -> BaseColor
    // =====================================================================

    private static void BuildQ2_MaskedChannel(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_Tex2_A";
        Create(ctx, a2);
        string tex = Sample(ctx, a2, Noise);
        string mask = Add(ctx, a2, "ComponentMask",
            ("r", true), ("g", true), ("b", true), ("a", false));

        Link(ctx, a2, tex, mask, "Input", "R");
        Link(ctx, a2, mask, "Material", "BaseColor");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionTextureSample", 1),
            ("MaterialExpressionComponentMask", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionComponentMask");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionComponentMask", "Input");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_Tex2_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_Tex2_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionTextureSample", 1),
            ("MaterialExpressionComponentMask", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionComponentMask");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionComponentMask", "Input");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: Multiply(Tex.RGBA, Brightness) -> BaseColor
    // =====================================================================

    private static void BuildQ3_Brightness(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_Tex3_A";
        Create(ctx, a3);
        string tex = Sample(ctx, a3, Brick);
        string brightness = Add(ctx, a3, "ScalarParameter",
            ("name", "Brightness"), ("defaultValue", 1.0));
        string mul = Add(ctx, a3, "Multiply");

        Link(ctx, a3, tex, mul, "A", "RGBA");
        Link(ctx, a3, brightness, mul, "B");
        Link(ctx, a3, mul, "Material", "BaseColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionTextureSample", 1),
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionMultiply", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionMultiply");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionMultiply", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_Tex3_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_Tex3_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionTextureSample", 1),
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionMultiply", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionMultiply");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionMultiply", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q4: LinearInterpolate(TexA.RGBA, TexB.RGBA, Blend) -> BaseColor
    // =====================================================================

    private static void BuildQ4_TwoTextureLerp(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Mat_Tex4_A";
        Create(ctx, a4);
        string texA = Sample(ctx, a4, Rock);
        string texB = Sample(ctx, a4, Grass);
        string blend = Add(ctx, a4, "ScalarParameter",
            ("name", "Blend"), ("defaultValue", 0.5));
        string lerp = Add(ctx, a4, "LinearInterpolate");

        Link(ctx, a4, texA, lerp, "A", "RGBA");
        Link(ctx, a4, texB, lerp, "B", "RGBA");
        Link(ctx, a4, blend, lerp, "Alpha");
        Link(ctx, a4, lerp, "Material", "BaseColor");
        Finish(ctx, a4);
        ExpectExpressions(ctx, a4,
            ("MaterialExpressionTextureSample", 2),
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionLinearInterpolate", 1));
        ExpectOutputLink(ctx, a4, "BaseColor", "MaterialExpressionLinearInterpolate");
        ExpectExpressionInputLinks(ctx, a4, "MaterialExpressionLinearInterpolate", "A", "B", "Alpha");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a4);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b4 = "/Game/Tests/UE5_0/Mat_Tex4_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }), "saved", "save_asset Mat_Tex4_B");
        ExpectExpressions(ctx, b4,
            ("MaterialExpressionTextureSample", 2),
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionLinearInterpolate", 1));
        ExpectOutputLink(ctx, b4, "BaseColor", "MaterialExpressionLinearInterpolate");
        ExpectExpressionInputLinks(ctx, b4, "MaterialExpressionLinearInterpolate", "A", "B", "Alpha");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b4);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a4, b4);   // A/B parity (B saved above)
    }
}
