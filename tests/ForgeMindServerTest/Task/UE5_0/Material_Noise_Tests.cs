// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 117 - Material Noise (UE 5.0)
//        - from the UE 5.0 material task doc "material - noise"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - noise", which cannot be written in source)
//
// UMaterialExpressionNoise, UMaterialExpressionStep, UMaterialExpressionAppendVector,
// UMaterialExpressionConstant, UMaterialExpressionTextureCoordinate,
// UMaterialExpressionVectorParameter, UMaterialExpressionScalarParameter,
// UMaterialExpressionMultiply (UE 5.0.3 Materials/MaterialExpression*.h).
//
// This case fills the Order 117 slot that the in-graph tools case left when it was
// dropped by user decision: that doc asked for a reroute (whose only purpose is a hand
// moved control point, which the mandatory tidy pass that follows every bridge-built
// material erases) and for a composite (which no headless path can build - its pin lists
// come from an open material editor). Nothing here overlaps the remaining docs of this
// group: "Noise" was named by no other case, and neither was "Step".
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for Noise and Step
//     (FindClassesFlexible("MaterialExpressionNoise") -> UMaterialExpressionNoise,
//      FindClassesFlexible("MaterialExpressionStep") -> UMaterialExpressionStep);
//     the other four classes are the ones the earlier cases already verified
//     (TextureCoordinate and ComponentMask in No. 111 / No. 114, ScalarParameter in
//     No. 78, VectorParameter in No. 114, Multiply everywhere).
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below ->
//     diagnostics (0), success=True. Run once before the first engine run and again after the
//     Position widen recorded below; the second run is what the case as committed matches.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - Noise's Position is an FExpressionInput (MaterialExpressionNoise.h:66-68) while
//         the doc writes "Position = UV" without ever declaring an UV node. A
//         MaterialExpressionTextureCoordinate(CoordinateIndex = 0) is therefore added on
//         both channels as the UV provider - the same source No. 111 uses for its U
//         channel - rather than leaving the doc's undeclared identifier unresolved.
//       - That UV cannot be wired straight in, and the engine said so rather than this file
//         guessing: FHLSLMaterialTranslator::Noise takes the position through
//         CoerceParameter(Position, MCT_Float3), a smaller-into-larger cast is refused and not
//         promoted, and the first run of this case was stopped by the compile gate with
//         "(Node Noise) Cannot cast from smaller type float2 to larger type float3."
//         (HLSLMaterialTranslator.cpp:3942, run 20261114_2033). Both channels therefore widen
//         the float2 coordinate with AppendVector(UV, Constant(0)): AppendVector adds the
//         component counts and yields MaterialFloat3, which is how the material editor's own
//         templates feed a UV into a position input. The doc's intent - the UV drives the
//         noise - stands; only its literal single wire was impossible.
//       - Scale is a float property, not a wire (MaterialExpressionNoise.h:75-79), so the
//         doc's numeric 8 / 4 land on the node. FilterWidth, Quality, NoiseFunction,
//         Levels, OutputMin / OutputMax, LevelScale and the tiling pair stay at the engine
//         defaults because the doc asks for none of them; authoring them here would
//         invent requirements.
//       - Step declares Y then X, both with RequiredInput = "false" and a ConstY / ConstX
//         fallback (MaterialExpressionStep.h:20-33). The doc wires Y = Noise and
//         X = Threshold, so no constant is authored and the pin order (Y first) is kept as
//         the engine declares it.
//       - The doc's "[Noise(Position = UV, Scale = 8)]" attribute form and its Mul(...) /
//         Step(Y: N, X: Threshold) call form are not the material DSL surface (see the
//         No. 75 note); the case uses the documented new Node { Pin = Source } form. The
//         DSL's new Constant(0) lowers to a MaterialExpressionConstant carrying "constant":0,
//         the same pairing No. 111 already uses against its step side ("R" property there and
//         here).
//       - Parameter surfaces follow the earlier rulings: the step command keys are
//         name / defaultValue (No. 78 scalar, No. 114 vector), the DSL keys are
//         [Parameter("Tint", Vector, Default = "...")] Vector4 and
//         [Parameter("Threshold", Float, Default = 0.5f)] float. The IR those two DSL
//         forms lower to names the types LinearColor and Scalar, which is exactly what the
//         step side produces, so the channels meet without a special case.
//   * Asset names Mat_Noise1_* / Mat_Noise2_* / Mat_Noise3_* occur in no existing case
//     and no existing baseline (checked against every case of this group and against the
//     snapshot files under TestRuns).
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same thing -
// here that also guards the AppendVector widen the engine forced, since the snapshot layer carries
// the nodes and their wires (level=graph, no coordinates) but not their positions.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the per-node input wires of each question, plus this snapshot layer.
//
// The parameter's *name* is still deliberately not re-asserted: the only such check in this group is
// a private helper of No. 78 (ExpectParameter), and copying it into a second case is the duplication
// spec section 8 forbids - if a name-level assertion is wanted across cases, it belongs in
// BlueprintTestHelper with No. 78 switched over to it.
// =========================================================================

public sealed class Material_Noise : ITestCase
{
    public string Name => "Material Noise (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 117;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_BaseNoise(ctx);
        BuildQ2_NoiseTinted(ctx);
        BuildQ3_NoiseThresholdStep(ctx);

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

    /// <summary>
    /// UV channel 0 widened to the float3 the noise needs, then the Noise scaled by the doc's number -
    /// the trio every question starts from.
    ///
    /// The widen is not optional: UMaterialExpressionTextureCoordinate compiles to a float2 while
    /// FHLSLMaterialTranslator::Noise coerces Position with CoerceParameter(Position, MCT_Float3), and a
    /// smaller-into-larger cast is refused rather than promoted - the engine answered
    /// "(Node Noise) Cannot cast from smaller type float2 to larger type float3." (HLSLMaterialTranslator.cpp:3942,
    /// run 20261114_2033). AppendVector adds the component counts (2 + 1 -> MaterialFloat3), which is how
    /// the material editor's own templates feed a UV into a position input, so the doc's intent - the UV
    /// drives the noise - survives while its literal single wire cannot.
    /// </summary>
    private static string ScaledNoise(TestContext ctx, string path, double scale)
    {
        string uv = Add(ctx, path, "TextureCoordinate", ("CoordinateIndex", 0));
        string zero = Add(ctx, path, "Constant", ("R", 0.0));
        string pos = Add(ctx, path, "AppendVector");
        Link(ctx, path, uv, pos, "A");
        Link(ctx, path, zero, pos, "B");
        string noise = Add(ctx, path, "Noise", ("Scale", scale));
        Link(ctx, path, pos, noise, "Position");
        return noise;
    }

    // =====================================================================
    // Q1: Noise(Position = UV widened to float3, Scale = 8) -> BaseColor
    // =====================================================================

    private static void BuildQ1_BaseNoise(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_Noise1_A";
        Create(ctx, a1);
        string noise = ScaledNoise(ctx, a1, 8.0);

        Link(ctx, a1, noise, "Material", "BaseColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionConstant", 1),
            ("MaterialExpressionAppendVector", 1),
            ("MaterialExpressionNoise", 1));
        ExpectOutputLink(ctx, a1, "BaseColor", "MaterialExpressionNoise");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionAppendVector", "A", "B");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionNoise", "Position");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_Noise1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_Noise1_B");
        ExpectExpressions(ctx, b1,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionConstant", 1),
            ("MaterialExpressionAppendVector", 1),
            ("MaterialExpressionNoise", 1));
        ExpectOutputLink(ctx, b1, "BaseColor", "MaterialExpressionNoise");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionAppendVector", "A", "B");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionNoise", "Position");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: Noise(Scale = 4) * Tint(0.5, 0.8, 1, 1) -> BaseColor
    // =====================================================================

    private static void BuildQ2_NoiseTinted(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_Noise2_A";
        Create(ctx, a2);
        string noise = ScaledNoise(ctx, a2, 4.0);
        string tint = Add(ctx, a2, "VectorParameter", ("name", "Tint"), ("defaultValue", "0.5,0.8,1,1"));
        string mul = Add(ctx, a2, "Multiply");

        Link(ctx, a2, noise, mul, "A");
        Link(ctx, a2, tint, mul, "B");
        Link(ctx, a2, mul, "Material", "BaseColor");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionConstant", 1),
            ("MaterialExpressionAppendVector", 1),
            ("MaterialExpressionNoise", 1),
            ("MaterialExpressionVectorParameter", 1),
            ("MaterialExpressionMultiply", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionMultiply");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionAppendVector", "A", "B");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionMultiply", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_Noise2_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_Noise2_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionConstant", 1),
            ("MaterialExpressionAppendVector", 1),
            ("MaterialExpressionNoise", 1),
            ("MaterialExpressionVectorParameter", 1),
            ("MaterialExpressionMultiply", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionMultiply");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionAppendVector", "A", "B");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionMultiply", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: Step(Y = Noise(Scale = 8), X = Threshold) -> BaseColor
    // =====================================================================

    private static void BuildQ3_NoiseThresholdStep(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_Noise3_A";
        Create(ctx, a3);
        string noise = ScaledNoise(ctx, a3, 8.0);
        string threshold = Add(ctx, a3, "ScalarParameter", ("name", "Threshold"), ("defaultValue", 0.5));
        string step = Add(ctx, a3, "Step");

        Link(ctx, a3, noise, step, "Y");
        Link(ctx, a3, threshold, step, "X");
        Link(ctx, a3, step, "Material", "BaseColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionConstant", 1),
            ("MaterialExpressionAppendVector", 1),
            ("MaterialExpressionNoise", 1),
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionStep", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionStep");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionAppendVector", "A", "B");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionStep", "Y", "X");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_Noise3_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_Noise3_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionTextureCoordinate", 1),
            ("MaterialExpressionConstant", 1),
            ("MaterialExpressionAppendVector", 1),
            ("MaterialExpressionNoise", 1),
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionStep", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionStep");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionAppendVector", "A", "B");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionStep", "Y", "X");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
