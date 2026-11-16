// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 123 - Material Coordinate Transform (UE 5.0)
//        - from the UE 5.0 material task doc "material - coordinate transform"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - coordinate transform", which cannot be written in source)
//
// UMaterialExpressionPanner, UMaterialExpressionRotator, UMaterialExpressionBumpOffset,
// UMaterialExpressionTextureCoordinate, UMaterialExpressionTextureSample
// (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for the four subject classes; TextureSample
//     and TextureCoordinate are the shapes No. 118 and No. 111 already verified, BumpOffset
//     the one No. 111 question 3 places.
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - Panner declares the inputs Coordinate / Time / Speed and the float properties SpeedX
//         and SpeedY (MaterialExpressionPanner.h:20-40). The doc's "Speed = (0.1, 0)" is a
//         two-component literal for a node that carries two scalars, so question 1 authors
//         SpeedX = 0.1 and SpeedY = 0 and leaves the optional Speed input unwired.
//       - Rotator has no Angle property at all: it declares CenterX / CenterY / Speed plus the
//         Coordinate / Time inputs (MaterialExpressionRotator.h:18-38). The doc's "Angle = 0.5"
//         is therefore written as the node's Speed = 0.5, which is the quantity that rotates
//         the UV over time; nothing is invented to keep the doc's word.
//       - BumpOffset declares Coordinate / Height / NormalOffset inputs with the HeightRatio and
//         ReferencePlane floats (MaterialExpressionBumpOffset.h:18-35); question 3 wires
//         Coordinate and Height exactly as the doc asks and leaves the two floats and the
//         NormalOffset input at the engine defaults, because the doc names no value for them.
//       - The animated coordinate reaches the sample through its Coordinates input
//         (MaterialExpressionTextureSample.h), which is the pin the doc's
//         "Tex.RGBA.Coordinates(...)" was trying to express; the sample's RGBA output index is
//         the one No. 118 resolved the same way.
//       - The doc's [Panner(Speed = ...)] / [Rotator(Angle = ...)] / [TextureSample(...)]
//         attribute forms and its member-call chain are not the material DSL surface (see the
//         No. 75 note); the case uses new Node { Pin = Source } throughout.
//   * Texture note: the doc names /Game/T_Brick and /Game/T_Height, neither of which exists.
//     Following the No. 74 ruling both channels use StarterContent instead - T_Brick_Clay_New_D
//     for the sampled color and T_Perlin_Noise_M for the height data.
//   * Asset names Mat_Panner1_* / Mat_Rotator1_* / Mat_Bump1_* occur in no existing case or
//     baseline.
//
// Assertion shape, fixed after the first engine run (run 20261115_1048): the Coordinate -> Coordinates
// wire is checked with ExpectExpressionInputLinkFrom (consumer class, pin, provider class) rather than
// ExpectExpressionInputLinks. Question 3 holds two TextureSample nodes - the height map and the diffuse
// map - and the pin-only helper reads the first node of that class, which is the height sample; it is
// unwired by design, so the check failed on the right graph. Naming the provider on both sides is what
// makes the assertion unambiguous, and it also covers questions 1 and 2, where a single sample made the
// old form accidentally correct.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// The pairing helper above proves a wire exists; it cannot say which of two same-class nodes holds
// it, so in question 3 - where a height sample and a diffuse sample share the class - the snapshot
// is the check that freezes the per-node assignment, including the height sample's deliberately
// unwired Coordinates. Coverage is the step commands' business flags, the read-back count of the
// named expressions, the root output link, the named provider wires, plus this snapshot layer.
// =========================================================================

public sealed class Material_CoordinateTransform : ITestCase
{
    public string Name => "Material Coordinate Transform (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 123;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Panner(ctx);
        BuildQ2_Rotator(ctx);
        BuildQ3_BumpOffsetParallax(ctx);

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

    private static string Uv0(TestContext ctx, string path)
        => Add(ctx, path, "TextureCoordinate", ("CoordinateIndex", 0));

    private static string SampleBrick(TestContext ctx, string path)
        => Add(ctx, path, "TextureSample", ("texture", Brick));

    // =====================================================================
    // Q1: Panner(UV, SpeedX = 0.1) -> TextureSample.Coordinates -> BaseColor
    // =====================================================================

    private static void BuildQ1_Panner(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_Panner1_A";
        Create(ctx, a1);
        string uv = Uv0(ctx, a1);
        string pan = Add(ctx, a1, "Panner", ("SpeedX", 0.1), ("SpeedY", 0.0));
        string tex = SampleBrick(ctx, a1);

        Link(ctx, a1, uv, pan, "Coordinate");
        Link(ctx, a1, pan, tex, "Coordinates");
        Link(ctx, a1, tex, "Material", "BaseColor", "RGBA");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionPanner", 1),
            ("MaterialExpressionTextureSample", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionTextureSample");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionPanner", "Coordinate");
        ExpectExpressionInputLinkFrom(ctx, a1, "MaterialExpressionTextureSample", "Coordinates", "MaterialExpressionPanner");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_Panner1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_Panner1_B");
        ExpectExpressions(ctx, b1,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionPanner", 1),
            ("MaterialExpressionTextureSample", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionTextureSample");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionPanner", "Coordinate");
        ExpectExpressionInputLinkFrom(ctx, b1, "MaterialExpressionTextureSample", "Coordinates", "MaterialExpressionPanner");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: Rotator(UV, Speed = 0.5) -> TextureSample.Coordinates -> BaseColor
    // =====================================================================

    private static void BuildQ2_Rotator(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_Rotator1_A";
        Create(ctx, a2);
        string uv = Uv0(ctx, a2);
        string rot = Add(ctx, a2, "Rotator", ("Speed", 0.5));
        string tex = SampleBrick(ctx, a2);

        Link(ctx, a2, uv, rot, "Coordinate");
        Link(ctx, a2, rot, tex, "Coordinates");
        Link(ctx, a2, tex, "Material", "BaseColor", "RGBA");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionRotator", 1),
            ("MaterialExpressionTextureSample", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionTextureSample");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionRotator", "Coordinate");
        ExpectExpressionInputLinkFrom(ctx, a2, "MaterialExpressionTextureSample", "Coordinates", "MaterialExpressionRotator");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_Rotator1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_Rotator1_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionRotator", 1),
            ("MaterialExpressionTextureSample", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionTextureSample");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionRotator", "Coordinate");
        ExpectExpressionInputLinkFrom(ctx, b2, "MaterialExpressionTextureSample", "Coordinates", "MaterialExpressionRotator");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: BumpOffset(UV, Height = HeightMap.R) -> Diffuse.Coordinates -> BaseColor
    // =====================================================================

    private static void BuildQ3_BumpOffsetParallax(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_Bump1_A";
        Create(ctx, a3);
        string uv = Uv0(ctx, a3);
        string height = Add(ctx, a3, "TextureSample", ("texture", Noise));
        string bump = Add(ctx, a3, "BumpOffset");
        string diffuse = SampleBrick(ctx, a3);

        Link(ctx, a3, uv, bump, "Coordinate");
        Link(ctx, a3, height, bump, "Height", "R");
        Link(ctx, a3, bump, diffuse, "Coordinates");
        Link(ctx, a3, diffuse, "Material", "BaseColor", "RGBA");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionTextureSample", 2),
            ("MaterialExpressionBumpOffset", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionTextureSample");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionBumpOffset", "Coordinate", "Height");
        ExpectExpressionInputLinkFrom(ctx, a3, "MaterialExpressionTextureSample", "Coordinates", "MaterialExpressionBumpOffset");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_Bump1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_Bump1_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionTextureSample", 2),
            ("MaterialExpressionBumpOffset", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionTextureSample");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionBumpOffset", "Coordinate", "Height");
        ExpectExpressionInputLinkFrom(ctx, b3, "MaterialExpressionTextureSample", "Coordinates", "MaterialExpressionBumpOffset");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
