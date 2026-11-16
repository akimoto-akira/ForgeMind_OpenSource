// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 128 - Material Runtime Virtual Texture (UE 5.0)
//        - from the UE 5.0 material task doc "material - runtime virtual texture"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - runtime virtual texture RVT", which cannot be written in source)
//
// UMaterialExpressionRuntimeVirtualTextureSample,
// UMaterialExpressionRuntimeVirtualTextureReplace (UE 5.0.3
// Materials/MaterialExpression*.h); RuntimeVirtualTextureSampleParameter and
// RuntimeVirtualTextureOutput are the doc's other subjects - see the dropped question.
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for all four RVT classes.
//     RuntimeVirtualTextureOutput is the one concrete UCLASS derived from
//     UMaterialExpressionCustomOutput, which No. 126 records as abstract.
//   * ForgeMind.SpkTool "translate" on the two B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - The sample's outputs are BaseColor / Specular / Roughness / Normal / WorldHeight / Mask,
//         in that order, from UMaterialExpressionRuntimeVirtualTextureSample::InitOutputs
//         (MaterialExpressions.cpp). The doc's "S.Color" names none of them; question 1 takes the
//         first output, BaseColor, which is the color channel the doc means.
//       - An unbound sample is legal here and that is the engine's own decision, not this case's:
//         UMaterialExpressionRuntimeVirtualTextureSample::Compile only errors when the node is a
//         parameter with a real ParameterName, and otherwise falls through to its documented
//         "fallback to a sensible default value if the output isn't valid" path. Question 1 therefore
//         builds the plain sample with no VirtualTexture asset bound - the doc's /Game/RVT/MyRVT
//         does not exist in this project and nothing else of the class does.
//       - RuntimeVirtualTextureReplace declares Default and VirtualTextureOutput
//         (MaterialExpressionRuntimeVirtualTextureReplace.h:22-29); the doc's "VirtualTexture" pin
//         name does not exist, so question 3 wires VirtualTextureOutput. Both of the node's type
//         hooks answer MCT_Unknown, which is why a constant pair passes through it unchanged.
//       - The doc's [Const3(...)] attribute form and its RVTReplace(Default:, VirtualTexture:) call
//         form are not the material DSL surface (see the No. 75 note); the case uses
//         new Constant3Vector(...) and new Node { Pin = Source }.
//
// Question 2 dropped, with the engine evidence rather than a substitute: UMaterialExpressionRuntimeVirtualTextureSampleParameter
// inherits HasAParameterName, so once it carries the name the doc asks for ("RVTParam") its Compile
// takes the parameter branch and returns Compiler->Error(TEXT("Missing input Virtual Texture")) unless a
// URuntimeVirtualTexture asset is bound (MaterialExpressions.cpp, the sample's validity checks). This project
// contains no RuntimeVirtualTexture asset, and the bridge exposes no create command for one (its create_* set
// covers materials, material functions, parameter collections, blueprints, data tables and input assets - not
// fonts or virtual textures), so the question cannot be answered without inventing an asset path, which the
// collaboration spec forbids. Its plain-sample sibling still runs as question 1, so the class family is covered
// as far as this engine version and this content set allow; making question 2 real needs a virtual-texture
// asset entry point - a decision for the doc's owner.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. Two questions survive here (question 2 was
// dropped, see above), so six reads in total.
// Two things make the snapshot load-bearing in this case rather than decorative. Question 1 builds the
// sample with no URuntimeVirtualTexture bound - the shape the engine accepts and answers with its
// documented fallback values - and that deliberate unbound state is exactly what the baseline records;
// it is also why the shared texture rule had to learn to skip the VirtualTextureSample family, whose
// class name carries the "TextureSample" substring while the class has no Texture property at all (see
// AssertTextureReferencesResolve). In question 3 the reader emits the Constant family's value, so the
// baseline freezes which colour sits on Default and which on VirtualTextureOutput; the node's type hooks
// answer MCT_Unknown, so a swap there would pass every count and wire check in this file.
// =========================================================================

public sealed class Material_RuntimeVirtualTexture : ITestCase
{
    public string Name => "Material Runtime Virtual Texture (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 128;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_SampleColor(ctx);
        BuildQ3_ReplaceInVirtualTexturePass(ctx);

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

    // =====================================================================
    // Q1: RuntimeVirtualTextureSample.BaseColor -> BaseColor
    // =====================================================================

    private static void BuildQ1_SampleColor(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_RVT1_A";
        Create(ctx, a1);
        string sample = Add(ctx, a1, "RuntimeVirtualTextureSample");

        Link(ctx, a1, sample, "Material", "BaseColor", "BaseColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1, ("MaterialExpressionRuntimeVirtualTextureSample", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionRuntimeVirtualTextureSample");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_RVT1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_RVT1_B");
        ExpectExpressions(ctx, b1, ("MaterialExpressionRuntimeVirtualTextureSample", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionRuntimeVirtualTextureSample");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: RuntimeVirtualTextureReplace(Default = red, VirtualTextureOutput = blue) -> BaseColor
    // =====================================================================

    private static void BuildQ3_ReplaceInVirtualTexturePass(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_RVT3_A";
        Create(ctx, a3);
        string red = Add(ctx, a3, "Constant3Vector", ("constant", "(R=1,G=0,B=0)"));
        string blue = Add(ctx, a3, "Constant3Vector", ("constant", "(R=0,G=0,B=1)"));
        string replace = Add(ctx, a3, "RuntimeVirtualTextureReplace");

        Link(ctx, a3, red, replace, "Default");
        Link(ctx, a3, blue, replace, "VirtualTextureOutput");
        Link(ctx, a3, replace, "Material", "BaseColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionRuntimeVirtualTextureReplace", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionRuntimeVirtualTextureReplace");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionRuntimeVirtualTextureReplace",
            "Default", "VirtualTextureOutput");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_RVT3_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_RVT3_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionRuntimeVirtualTextureReplace", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionRuntimeVirtualTextureReplace");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionRuntimeVirtualTextureReplace",
            "Default", "VirtualTextureOutput");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
