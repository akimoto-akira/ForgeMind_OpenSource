// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 230 - Material Cross-Domain Link (UE 5.0)
//           - from the material-and-appearance cross-domain link task doc
//
// Three chained questions:
//   Q1: image-domain texture -> material Texture2D parameter default value
//   Q2: material instance constant -> texture parameter override
//   Q3: static mesh slot 0 -> material instance constant (end-to-end chain)
//
// Verification chain (collaboration spec sections 5 / 17, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for
//     MaterialExpressionTextureSampleParameter2D, MaterialInstanceConstant,
//     MaterialInstanceConstantFactoryNew.
//   * ForgeMind.SpkTool "translate" on the B-side DSL blocks -> 0 diagnostics.
//   * Engine facts: UMaterialInstanceConstant::SetTextureParameterValueEditorOnly
//     (MaterialInstanceConstant.h:90) is a C++ editor API with no UFUNCTION, so
//     it is not an engine-callable DSL/BP name; UStaticMesh::SetMaterial(int32,
//     UMaterialInterface*) is declared at StaticMesh.h:1829. Both are Companion
//     binding mechanisms, not test-side symbols.
//   * Cross-block implicit alias (Core Syntax.md section 11.5): [Parent("Link_Texture_B")]
//     uses the bare declaration name, which the parser resolves to the earlier
//     block's asset path. Passing an already-absolute path there is re-expanded
//     by ExpandAliases and yields a doubled prefix; the DSL uses the documented
//     bare-name form rather than masking that translator defect.
//   * Paths follow the UE5_0 test group (/Game/Tests/UE5_0/) instead of the
//     task doc's /Game/Tests/HS5_0/ prefix.
//
// No mis-touch comparison is inserted: the user has not named this file for
// baseline seeding (spec section 8).
// =========================================================================

public sealed class Material_CrossDomainLink : ITestCase
{
    public string Name => "Material Cross-Domain Link (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 230;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_TextureAsMaterialParameter(ctx);
        BuildQ2_MicTextureOverride(ctx);
        BuildQ3_MeshBindsMic(ctx);

        await Task.CompletedTask;
    }

    private const string TexA = "/Game/Tests/UE5_0/Link_Texture_Tex_A";
    private const string TexB = "/Game/Tests/UE5_0/Link_Texture_Tex_B";
    private const string MatA = "/Game/Tests/UE5_0/Link_Texture_A";
    private const string MatB = "/Game/Tests/UE5_0/Link_Texture_B";
    private const string MicA = "/Game/Tests/UE5_0/Link_MIC_A";
    private const string MicB = "/Game/Tests/UE5_0/Link_MIC_B";
    private const string MeshA = "/Game/Tests/UE5_0/Link_Mesh_A";
    private const string MeshB = "/Game/Tests/UE5_0/Link_Mesh_B";

    private static JsonObject ReadDefinition(TestContext ctx, string path, string level = "full")
    {
        var response = EditorCall(ctx, "get_asset_ir", new { path, level });
        StepOk(ctx, response, "success", $"get_asset_ir {level} {path}");
        var ir = response["response"];
        ctx.AssertTrue(ir?["definition"] is JsonObject,
            $"{path}: get_asset_ir response missing definition");
        return ir!["definition"]!.AsObject();
    }

    private static string TextOf(JsonNode? node) => node?.GetValue<string>() ?? "";

    // =====================================================================
    // Q1: image-domain texture as material Texture2D parameter
    // =====================================================================

    private static void BuildQ1_TextureAsMaterialParameter(TestContext ctx)
    {
        // A side: image domain produces the texture, then material domain
        // declares a Texture2D parameter whose default is that texture.
        ApplyImageCreate(ctx, TexA, "texture2d",
            ImageCanvas(256, 256, "sRGB", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Link_Texture_Tex_A");
        AddImageStep(ctx, TexA, "noise", "Grain", new
        {
            type = "FBM",
            seed = 7,
            scale = 0.1,
            octaves = 3,
        });
        AddImageStep(ctx, TexA, "gradient", "Sand", new Dictionary<string, object?>
        {
            ["type"] = "Linear",
            ["from"] = new double[] { 0, 1 },
            ["to"] = new double[] { 1, 0 },
            ["stops"] = new object[]
            {
                new object[] { 0, new double[] { 0.2, 0.2, 0.2, 1 } },
                new object[] { 1, new double[] { 0.8, 0.7, 0.5, 1 } },
            },
        });

        var materialPayload = new Dictionary<string, object?>
        {
            ["assetType"] = "material",
            ["path"] = MatA,
            ["mode"] = "create",
            ["save"] = true,
            ["definition"] = new Dictionary<string, object?>
            {
                ["materialSettings"] = new Dictionary<string, object?>(),
                ["parameters"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["name"] = "BaseColorTexture",
                        ["type"] = "Texture2D",
                        ["defaultValue"] = TexA + ".uasset",
                        ["samplerType"] = "SAMPLERTYPE_Color",
                    },
                },
                ["nodes"] = Array.Empty<object>(),
                ["materialOutputs"] = new Dictionary<string, object?>
                {
                    ["BaseColor"] = new Dictionary<string, object?>
                    {
                        ["sourceNodeId"] = "param_BaseColorTexture",
                        ["sourceOutputIndex"] = 0,
                    },
                },
            },
        };
        StepOk(ctx, EditorCall(ctx, "apply_asset_ir", materialPayload),
            "success", $"apply_asset_ir create {MatA}");

        string imageTextA = NormalizedImageGraphText(ctx, TexA);
        ctx.AssertTrue(imageTextA.Contains("noise") && imageTextA.Contains("gradient"),
            "Link_Texture_Tex_A: noise and gradient must enter canonical IR");
        AssertTextureMaterialShape(ctx, MatA, "Link_Texture_Tex_A");

        // B side: one DSL distribution with both domains.
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = TexB }),
            "saved", $"save_asset {TexB}");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = MatB }),
            "saved", $"save_asset {MatB}");

        AssertImageGraphsEqual(ctx, TexA, TexB);
        AssertTextureMaterialShape(ctx, MatB, "Link_Texture_Tex_B");
    }

    private static void AssertTextureMaterialShape(TestContext ctx, string path, string expectedTextureName)
    {
        var definition = ReadDefinition(ctx, path);
        var nodes = definition["nodes"]?.AsArray();
        ctx.AssertTrue(nodes is { Count: 1 },
            $"{path}: expected exactly one material expression node");
        var node = nodes![0]!.AsObject();
        ctx.AssertTrue(TextOf(node["type"]) == "MaterialExpressionTextureSampleParameter2D",
            $"{path}: expected MaterialExpressionTextureSampleParameter2D, got {TextOf(node["type"])}");
        ctx.AssertTrue(TextOf(node["parameterName"]) == "BaseColorTexture",
            $"{path}: parameterName must be BaseColorTexture");
        ctx.AssertTrue(TextOf(node["texture"]).Contains(expectedTextureName, StringComparison.Ordinal),
            $"{path}: texture parameter must resolve to {expectedTextureName}, got {TextOf(node["texture"])}");

        var output = definition["materialOutputs"]?["BaseColor"]?.AsObject();
        ctx.AssertTrue(output is not null,
            $"{path}: materialOutputs.BaseColor must be connected");
        ctx.AssertTrue(TextOf(output!["sourceNodeId"]) == TextOf(node["id"]),
            $"{path}: BaseColor must be wired from the BaseColorTexture parameter node");
        ctx.AssertTrue(output!["sourceOutputIndex"]?.GetValue<int>() == 0,
            $"{path}: BaseColor sourceOutputIndex must be 0");
    }

    // =====================================================================
    // Q2: material instance constant texture parameter override
    // =====================================================================

    private static void BuildQ2_MicTextureOverride(TestContext ctx)
    {
        // A side: apply_asset_ir in create mode with parent + parameterOverrides.
        var payload = new Dictionary<string, object?>
        {
            ["assetType"] = "material_instance_constant",
            ["path"] = MicA,
            ["mode"] = "create",
            ["save"] = true,
            ["definition"] = new Dictionary<string, object?>
            {
                ["parent"] = MatA,
                ["parameterOverrides"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["name"] = "BaseColorTexture",
                        ["paramType"] = "Texture2D",
                        ["value"] = TexA,
                    },
                },
            },
        };
        StepOk(ctx, EditorCall(ctx, "apply_asset_ir", payload),
            "success", $"apply_asset_ir create {MicA}");
        AssertMicShape(ctx, MicA, "Link_Texture_A", "Link_Texture_Tex_A");

        // B side: [MaterialInstance] with the parent's bare declaration name
        // (cross-block implicit alias) and [ParameterOverride].
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = MicB }),
            "saved", $"save_asset {MicB}");
        AssertMicShape(ctx, MicB, "Link_Texture_B", "Link_Texture_Tex_B");
    }

    private static void AssertMicShape(TestContext ctx, string path, string expectedParent, string expectedTexture)
    {
        var definition = ReadDefinition(ctx, path);
        ctx.AssertTrue(TextOf(definition["parent"]).Contains(expectedParent, StringComparison.Ordinal),
            $"{path}: parent must reference {expectedParent}, got {TextOf(definition["parent"])}");
        var overrides = definition["parameterOverrides"]?.AsArray();
        ctx.AssertTrue(overrides is { Count: 1 },
            $"{path}: expected exactly one texture parameter override");
        var entry = overrides![0]!.AsObject();
        ctx.AssertTrue(TextOf(entry["name"]) == "BaseColorTexture",
            $"{path}: override name must be BaseColorTexture");
        ctx.AssertTrue(TextOf(entry["type"]) == "Texture2D",
            $"{path}: override type must be Texture2D");
        ctx.AssertTrue(TextOf(entry["asset"]).Contains(expectedTexture, StringComparison.Ordinal),
            $"{path}: override asset must resolve to {expectedTexture}, got {TextOf(entry["asset"])}");
    }

    // =====================================================================
    // Q3: static mesh slot 0 bound to the material instance constant
    // =====================================================================

    private static void BuildQ3_MeshBindsMic(TestContext ctx)
    {
        // A side: modeling domain static_mesh with settings.material = MIC.
        ApplyModelingCreate(ctx, MeshA, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["material"] = MicA },
        });
        AddModelingStep(ctx, MeshA, "box", "Box",
            new { size = new double[] { 100, 100, 100 }, name = "Box" });
        AddModelingStep(ctx, MeshA, "bevel", null,
            new { edges = "all", width = 2, segments = 2, on = "Box" });

        var defA = ReadDefinition(ctx, MeshA);
        ctx.AssertTrue(TextOf(defA["settings"]?["material"]) == MicA,
            $"{MeshA}: settings.material must be {MicA}");
        string pipelineA = NormalizedModelingGraphText(ctx, MeshA).Replace(MicA, "<MIC>", StringComparison.Ordinal);
        ctx.AssertTrue(pipelineA.Contains("box") && pipelineA.Contains("bevel"),
            $"{MeshA}: box and bevel must enter canonical IR");

        // B side: DSL geometry + settings.material = MIC.
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = MeshB }),
            "saved", $"save_asset {MeshB}");

        var defB = ReadDefinition(ctx, MeshB);
        ctx.AssertTrue(TextOf(defB["settings"]?["material"]) == MicB,
            $"{MeshB}: settings.material must be {MicB}");
        string pipelineB = NormalizedModelingGraphText(ctx, MeshB).Replace(MicB, "<MIC>", StringComparison.Ordinal);
        ctx.AssertTrue(pipelineA == pipelineB,
            "Link_Mesh_A / Link_Mesh_B: geometry sequence and material binding shape must match");
    }
}
