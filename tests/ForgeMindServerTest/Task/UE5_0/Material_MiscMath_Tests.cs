// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 124 - Material Misc Math (UE 5.0)
//        - from the UE 5.0 material task doc "material - misc math / utility
//          expressions" (Tasks material group; the doc file name is the Chinese
//          phrase for that, which cannot be written in source)
//
// UMaterialExpressionBlackBody, UMaterialExpressionRotateAboutAxis,
// UMaterialExpressionSmoothStep, UMaterialExpressionSign,
// UMaterialExpressionAppendVector, UMaterialExpressionWorldPosition,
// UMaterialExpressionScalarParameter, UMaterialExpressionVectorParameter,
// UMaterialExpressionComponentMask (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for BlackBody, RotateAboutAxis, SmoothStep
//     and Sign. The doc header also lists Sobol / TemporalSobol / EyeAdaptation / LightmapUVs
//     / PreSkinnedPosition - all present in the index - but no question asks for them, so
//     none is invented here (the same rule No. 96 and No. 111 apply to a doc's unused list).
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - BlackBody's single input is named Temp, not the doc's "Temperature" wording
//         (the doc names the scalar parameter feeding it, in Chinese, which cannot be written
//         in source): the parameter is wired to Temp.
//       - RotateAboutAxis declares NormalizedRotationAxis / RotationAngle / PivotPoint / Position plus
//         the float Period (MaterialExpressionRotateAboutAxis.h:16-31), and - unlike most of this group -
//         none of those four inputs carries RequiredInput = "false": Compile refuses the node on each one
//         in turn (MaterialExpressions.cpp, "Missing RotateAboutAxis input <name>"). The first run proved
//         the point: wiring the three the doc names left PivotPoint dangling and the engine answered
//         "(Node RotateAboutAxis) Missing RotateAboutAxis input PivotPoint" (run 20261115_1416). The doc
//         names no pivot, so both channels feed it the origin - a Constant3Vector(0,0,0) - which rotates
//         about the world origin, the reading the doc's illustration carries; that is an engine-fact
//         addition of the No. 85 / No. 113 kind, not a requirement invented for the node.
//       - Period is a divisor in the generated angle (2 * PI / Period) and is not an input, so it stays at
//         the engine default: the doc names no value for it.
//       - The axis the doc hands over is a VectorParameter (a float4) and it reaches the node through a
//         ComponentMask(R,G,B) rather than directly. The node would accept either: Compile only ForceCasts
//         the axis to float3, and a forced cast permits the truncation (a float4 passes with W dropped), so
//         this is not the direction that errors - the plain coercion of No. 117's float2 into Noise.Position
//         is (FHLSLMaterialTranslator::CastValue). The mask is kept because it states the truncation in the
//         graph instead of letting it happen inside the translator, and because No. 122 records the same
//         narrowing for the dot and cross products.
//       - SmoothStep declares Value / Min / Max as optional inputs with ConstValue / ConstMin /
//         ConstMax floats behind them (MaterialExpressionSmoothStep.h:16-36). The doc's
//         "X=V, Min=0, Max=1" therefore becomes Value wired to the parameter while 0 and 1 land
//         on the two constants - the node's own fallback path.
//       - Sign's input is Input (MaterialExpressionSign.h). Question 3 ends the same way the doc's
//         B side does: AppendVector over the two floats, giving the two-component value that
//         No. 114 question 2 already shows BaseColor accepting.
//       - The doc's [ScalarParam] / [VectorParam] / [WorldPosition] attribute forms and its
//         BlackBody(...) / RotateAboutAxis(Axis:, Angle:, P:) / Append(...) / SmoothStep(...) /
//         Sign(...) call forms are not the material DSL surface (see the No. 75 note); the case
//         uses [Parameter("...", ...)] and new Node { Pin = Source }.
//   * Overlap kept on purpose: BlackBody and InverseLinearInterpolate also appear in the
//     "special math" doc's list (transcribed as No. 111), but that case never built them - its
//     three questions cover Fmod, ConstantBiasScale, Dot, Cross, DDX, DDY, DeriveNormalZ and
//     BumpOffset. Question 1 here is the first transcription of BlackBody in this group.
//   * Asset names Mat_BB1_* / Mat_RotA1_* / Mat_Misc3_* occur in no existing case or baseline.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the per-node input wires of each question, plus this snapshot layer.
//
// Two of these reads carry weight beyond the shape checks above. Question 2's PivotPoint is the input
// the engine's Compile demands while the doc names no pivot (run 20261115_1416), and the origin is an
// authored choice both channels now share: the reader emits the Constant family's value, so the pivot
// really is inside the baseline, and a later edit that points it somewhere else surfaces here instead
// of silently rotating about another centre.
//
// What question 3's baseline does NOT freeze is worth stating so nobody assumes more than it holds:
// Min and Max are deliberately unwired while the node's own ConstMin / ConstMax floats carry 0 and 1,
// and the graph-level read reports only a whitelist of node properties - parameterName / defaultValue,
// the Constant family's value, localName, texture and the Custom node's code
// (ForgeMindIR_Material.cpp, CollectExpressionProperties). The snapshot therefore records that those
// two pins have no source, which is the wiring the doc asks for, but not the fallback numbers - they
// stay a property-side concern, checked nowhere in this case.
// =========================================================================

public sealed class Material_MiscMath : ITestCase
{
    public string Name => "Material Misc Math (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 124;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_BlackBody(ctx);
        BuildQ2_RotateAboutAxis(ctx);
        BuildQ3_SmoothStepAndSign(ctx);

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
    // Q1: BlackBody(Temp = TempK 6500) -> EmissiveColor
    // =====================================================================

    private static void BuildQ1_BlackBody(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_BB1_A";
        Create(ctx, a1);
        string tempK = Add(ctx, a1, "ScalarParameter", ("name", "TempK"), ("defaultValue", 6500.0));
        string bb = Add(ctx, a1, "BlackBody");

        Link(ctx, a1, tempK, bb, "Temp");
        Link(ctx, a1, bb, "Material", "EmissiveColor");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1,
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionBlackBody", 1));
        ExpectOutputLink(ctx, a1, "EmissiveColor", "MaterialExpressionBlackBody");
        ExpectExpressionInputLinks(ctx, a1, "MaterialExpressionBlackBody", "Temp");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_BB1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_BB1_B");
        ExpectExpressions(ctx, b1,
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionBlackBody", 1));
        ExpectOutputLink(ctx, b1, "EmissiveColor", "MaterialExpressionBlackBody");
        ExpectExpressionInputLinks(ctx, b1, "MaterialExpressionBlackBody", "Temp");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: RotateAboutAxis(Position = WorldPosition, Axis, Angle) -> WorldPositionOffset
    // =====================================================================

    private static void BuildQ2_RotateAboutAxis(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_RotA1_A";
        Create(ctx, a2);
        string axis = Add(ctx, a2, "VectorParameter", ("name", "Axis"), ("defaultValue", "0,0,1,0"));
        string axisRgb = Add(ctx, a2, "ComponentMask", ("r", true), ("g", true), ("b", true), ("a", false));
        string angle = Add(ctx, a2, "ScalarParameter", ("name", "Angle"), ("defaultValue", 1.5));
        string world = Add(ctx, a2, "WorldPosition");
        string pivot = Add(ctx, a2, "Constant3Vector", ("constant", "(R=0,G=0,B=0)"));
        string rot = Add(ctx, a2, "RotateAboutAxis");

        Link(ctx, a2, axis, axisRgb, "Input");
        Link(ctx, a2, axisRgb, rot, "NormalizedRotationAxis");
        Link(ctx, a2, angle, rot, "RotationAngle");
        Link(ctx, a2, pivot, rot, "PivotPoint");
        Link(ctx, a2, world, rot, "Position");
        Link(ctx, a2, rot, "Material", "WorldPositionOffset");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2,
            ("MaterialExpressionVectorParameter", 1),
            ("MaterialExpressionComponentMask", 1),
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionWorldPosition", 1),
            ("MaterialExpressionConstant3Vector", 1),
            ("MaterialExpressionRotateAboutAxis", 1));
        ExpectOutputLink(ctx, a2, "WorldPositionOffset", "MaterialExpressionRotateAboutAxis");
        ExpectExpressionInputLinks(ctx, a2, "MaterialExpressionRotateAboutAxis",
            "NormalizedRotationAxis", "RotationAngle", "PivotPoint", "Position");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_RotA1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_RotA1_B");
        ExpectExpressions(ctx, b2,
            ("MaterialExpressionVectorParameter", 1),
            ("MaterialExpressionComponentMask", 1),
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionWorldPosition", 1),
            ("MaterialExpressionConstant3Vector", 1),
            ("MaterialExpressionRotateAboutAxis", 1));
        ExpectOutputLink(ctx, b2, "WorldPositionOffset", "MaterialExpressionRotateAboutAxis");
        ExpectExpressionInputLinks(ctx, b2, "MaterialExpressionRotateAboutAxis",
            "NormalizedRotationAxis", "RotationAngle", "PivotPoint", "Position");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: Append(SmoothStep(V; 0,1), Sign(V)) -> BaseColor
    // =====================================================================

    private static void BuildQ3_SmoothStepAndSign(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_Misc3_A";
        Create(ctx, a3);
        string v = Add(ctx, a3, "ScalarParameter", ("name", "V"), ("defaultValue", 0.5));
        string smooth = Add(ctx, a3, "SmoothStep", ("ConstMin", 0.0), ("ConstMax", 1.0));
        string sign = Add(ctx, a3, "Sign");
        string append = Add(ctx, a3, "AppendVector");

        Link(ctx, a3, v, smooth, "Value");
        Link(ctx, a3, v, sign, "Input");
        Link(ctx, a3, smooth, append, "A");
        Link(ctx, a3, sign, append, "B");
        Link(ctx, a3, append, "Material", "BaseColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionSmoothStep", 1),
            ("MaterialExpressionSign", 1),
            ("MaterialExpressionAppendVector", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionAppendVector");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionSmoothStep", "Value");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionSign", "Input");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionAppendVector", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_Misc3_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_Misc3_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionScalarParameter", 1),
            ("MaterialExpressionSmoothStep", 1),
            ("MaterialExpressionSign", 1),
            ("MaterialExpressionAppendVector", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionAppendVector");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionSmoothStep", "Value");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionSign", "Input");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionAppendVector", "A", "B");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
