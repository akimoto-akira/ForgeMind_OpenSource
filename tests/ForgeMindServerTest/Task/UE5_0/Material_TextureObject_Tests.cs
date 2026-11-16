// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 119 - Material Texture Object (UE 5.0)
//        - from the UE 5.0 material task doc "material - texture object"
//
// UMaterialExpressionTextureObject, UMaterialExpressionTextureObjectParameter,
// UMaterialExpressionTextureProperty, UMaterialExpressionTextureSample
// (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for all four classes above.
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - TextureSample declares FExpressionInput TextureObject under
//         WITH_EDITORONLY_DATA (MaterialExpressionTextureSample.h:27-28), marked
//         RequiredInput = "false". TextureObject / TextureObjectParameter have no
//         Texture field of their own; it comes from UMaterialExpressionTextureBase
//         (MaterialExpressionTextureBase.h:23-24), so the step command's texture key
//         reaches the inherited property.
//       - TextureProperty declares FExpressionInput TextureObject and the enum
//         property Property (MaterialExpressionTextureProperty.h:32-37). The doc's
//         "TextureSize" is not the enum literal (TMTM_TextureSize), but the bridge's
//         ResolveEnumValue tolerates the suffix form and resolves it.
//       - The doc's Sample.TextureObject(Tex).RGBA chain is not the material DSL
//         surface (see the No. 75 note); the case uses
//         new TextureSample { TextureObject = Tex } and BaseColor = Sample.RGBA.
//       - TextureObjectParameter's parameter name is written by the step command's
//         name key; the DSL side writes ParameterName on the node.
//   * Texture note: the doc names /Game/T_Brick and /Game/T_Noise, neither of which
//     exists. Following the No. 74 ruling, both channels use StarterContent's
//     T_Brick_Clay_New_D and T_Perlin_Noise_M.
//   * Asset names Mat_TexObj1_* / Mat_TexObj2_* / Mat_TexProp1_* occur in no
//     existing case or baseline.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the per-node input wires of each question, plus this snapshot layer.
//
// One consequence of reading a snapshot here is worth recording: in questions 1 and 2 the sample is
// fed through its TextureObject input and carries no authored texture - that indirection is exactly
// what this doc is about - while question 3 has no sample at all. The snapshot read carries a rule
// that every TextureSample node must reference a texture, and it originally demanded a non-empty
// texture key on the node itself, which would have read these two questions as broken (a null object
// property is reported as JSON null rather than omitted). The rule now also accepts a source
// expression wired into the TextureObject pin - see AssertTextureReferencesResolve in
// BlueprintTestHelper - so the wire shape this case exists to cover stays readable.
// =========================================================================

public sealed class Material_TextureObject : ITestCase
{
    public string Name => "Material Texture Object (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 119;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_TextureObjectParameter(ctx);
        BuildQ2_TextureObject(ctx);
        BuildQ3_TextureProperty(ctx);

        await Task.CompletedTask;
    }

    private const string Brick = "/Game/StarterContent/Textures/T_Brick_Clay_New_D";
    private const string Noise = "/Game/StarterContent/Textures/T_Perlin_Noise_M";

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

    // =====================================================================
    // Q1: TextureObjectParameter -> TextureSample.TextureObject -> BaseColor
    // =====================================================================

    private static void BuildQ1_TextureObjectParameter(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_TexObj1_A";
        Create(ctx, a1);
        string param = Add(ctx, a1, "TextureObjectParameter",
            ("name", "Tex"), ("texture", Brick));
        string sample = Add(ctx, a1, "TextureSample");

        Link(ctx, a1, param, sample, "TextureObject");
        Link(ctx, a1, sample, "Material", "BaseColor", "RGBA");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1,
            ("MaterialExpressionTextureObjectParameter", 1),
            ("MaterialExpressionTextureSample", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionTextureSample");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionTextureSample", "TextureObject");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_TexObj1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_TexObj1_B");
        ExpectExpressions(ctx, b1,
            ("MaterialExpressionTextureObjectParameter", 1),
            ("MaterialExpressionTextureSample", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionTextureSample");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionTextureSample", "TextureObject");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: TextureObject -> TextureSample.TextureObject -> BaseColor
    // =====================================================================

    private static void BuildQ2_TextureObject(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_TexObj2_A";
        Create(ctx, a2);
        string obj = Add(ctx, a2, "TextureObject", ("texture", Noise));
        string sample = Add(ctx, a2, "TextureSample");

        Link(ctx, a2, obj, sample, "TextureObject");
        Link(ctx, a2, sample, "Material", "BaseColor", "RGBA");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionTextureObject", 1),
            ("MaterialExpressionTextureSample", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionTextureSample");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionTextureSample", "TextureObject");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_TexObj2_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_TexObj2_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionTextureObject", 1),
            ("MaterialExpressionTextureSample", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionTextureSample");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionTextureSample", "TextureObject");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: TextureProperty(TextureObject, TextureSize) -> BaseColor
    // =====================================================================

    private static void BuildQ3_TextureProperty(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_TexProp1_A";
        Create(ctx, a3);
        string obj = Add(ctx, a3, "TextureObject", ("texture", Brick));
        string prop = Add(ctx, a3, "TextureProperty", ("Property", "TextureSize"));

        Link(ctx, a3, obj, prop, "TextureObject");
        Link(ctx, a3, prop, "Material", "BaseColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionTextureObject", 1),
            ("MaterialExpressionTextureProperty", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionTextureProperty");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionTextureProperty", "TextureObject");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_TexProp1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_TexProp1_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionTextureObject", 1),
            ("MaterialExpressionTextureProperty", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionTextureProperty");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionTextureProperty", "TextureObject");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
