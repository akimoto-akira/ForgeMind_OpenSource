// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 127 - Material Font And Texture Utilities (UE 5.0)
//        - from the UE 5.0 material task doc "material - font / texture tools"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - font, texture and tool nodes", which cannot be written in source)
//
// UMaterialExpressionAntialiasedTextureMask (UE 5.0.3 Materials/MaterialExpression*.h);
// UMaterialExpressionFontSample, UMaterialExpressionFontSampleParameter and
// UMaterialExpressionCurveAtlasRowParameter are the doc's other subjects - see why only
// one question survives below.
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for AntialiasedTextureMask, FontSample,
//     FontSampleParameter and CurveAtlasRowParameter.
//   * ForgeMind.SpkTool "translate" on the B-side DSL block below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - AntialiasedTextureMask is not a mask fed by a wire: it derives from
//         UMaterialExpressionTextureSampleParameter2D and declares only the float Threshold and
//         the enum Channel (MaterialExpressionAntialiasedTextureMask.h:22-32). So the doc's
//         "Input = Tex.R" has no pin to land on - the node samples the texture it references -
//         and its "Width = 0.05" names a property the class does not have; neither is invented.
//         What the class does carry is authored on both channels: the texture it samples,
//         Threshold = 0.5 and Channel = Red, the enum cell TCC_Red written in the bare suffix form
//         ResolveEnumValue accepts (ETextureColorChannel is declared in that same header).
//       - The texture the doc calls /Game/T_Noise does not exist. Following the No. 74 ruling both
//         channels use StarterContent's T_Perlin_Noise_M.
//       - Opacity is only read by a translucent material, and the doc's own B side says so: both
//         channels create the asset with BlendMode = Translucent (the same domain/output pairing
//         No. 89 and No. 105 hold the bridge to).
//
// Questions 1 and 2 dropped, with the engine evidence rather than a substitute: UMaterialExpressionFontSample::Compile
// refuses the node when its Font property is null - CompilerError(Compiler, TEXT("Missing input Font")) - and only
// substitutes a default font under PLATFORM_EXCEPTIONS_DISABLED (MaterialExpressions.cpp, the FontSample Compile
// prologue). The project carries no UFont asset (nothing matching a font under its Content directory), the engine
// content of this source build exposes none either, and the bridge's command set has no create-font entry the way
// it has create_material, create_material_function or create_material_parameter_collection - so there is nothing
// legal to point the node at. The same wall blocks FontSampleParameter, which derives from FontSample and inherits
// that requirement. Question 1 and 2 would be red by construction, and per the collaboration spec a doc question is
// dropped on the engine's word with the reason recorded, not carried as a placeholder or answered with an invented
// asset path. Making these two questions real needs a font-asset entry point on the bridge side first - a decision
// for the doc's owner.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file). One
// question survives here (questions 1 and 2 were dropped, see above), so three reads: the A asset's
// self baseline, the B asset's self baseline, and the A/B parity read taken after B is saved.
// What this baseline holds that the three checks above do not: the graph-level read emits the texture
// a node references and the material's own settings (ForgeMindIR_Material.cpp), so the mask's texture
// substitution and the BlendMode that makes Opacity meaningful at all are both inside it. Neither the
// step path nor the DSL path asserts those two today - ExpectMaterialSetting reads the setting back
// but not the texture, and the expression count cannot see either.
// What this baseline does NOT hold, stated so nobody over-reads it: Threshold and Channel are ordinary
// node properties, and the graph-level read reports only a whitelist of them - parameterName /
// defaultValue, the Constant family's value, localName, texture and the Custom node's code - so the
// 0.5 threshold and the Red channel this doc asks for stay outside the snapshot, checked nowhere in
// this case.
// =========================================================================

public sealed class Material_FontTextureTools : ITestCase
{
    public string Name => "Material Font And Texture Utilities (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 127;

    public async Task Run(TestContext ctx)
    {
        BuildQ3_AntialiasedTextureMask(ctx);

        await Task.CompletedTask;
    }

    private const string Noise = "/Game/StarterContent/Textures/T_Perlin_Noise_M";

    // =====================================================================
    // Q3: AntialiasedTextureMask(T_Perlin, Channel = Red, Threshold = 0.5) -> Opacity
    // =====================================================================

    private static void BuildQ3_AntialiasedTextureMask(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_AAMask1_A";
        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = a3, domain = "Surface", blendMode = "Translucent",
        }), "created", "create_material Mat_AAMask1_A");

        string mask = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a3,
            expressionClass = "MaterialExpressionAntialiasedTextureMask",
            texture = Noise,
            Threshold = 0.5,
            Channel = "Red",
        }), "add MaterialExpressionAntialiasedTextureMask(Threshold=0.5,Channel=Red)");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a3, fromExpression = mask, fromPin = "", toExpression = "Material", toPin = "Opacity",
        }), "connected", "connect AntialiasedTextureMask -> Material.Opacity");

        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = a3 }),
            "compiled", "compile_material Mat_AAMask1_A");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = a3 }),
            "saved", "save_asset Mat_AAMask1_A");
        ExpectExpressions(ctx, a3, ("MaterialExpressionAntialiasedTextureMask", 1));
        ExpectMaterialSetting(ctx, a3, "BlendMode", "Translucent");
        ExpectOutputLink(ctx, a3, "Opacity", "MaterialExpressionAntialiasedTextureMask");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_AAMask1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_AAMask1_B");
        ExpectExpressions(ctx, b3, ("MaterialExpressionAntialiasedTextureMask", 1));
        ExpectMaterialSetting(ctx, b3, "BlendMode", "Translucent");
        ExpectOutputLink(ctx, b3, "Opacity", "MaterialExpressionAntialiasedTextureMask");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
