// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 125 - Material Misc Two (UE 5.0)
//        - from the UE 5.0 material task doc "material - misc 2"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - miscellaneous 2", which cannot be written in source)
//
// UMaterialExpressionPrecomputedAOMask, UMaterialExpressionLightmapUVs,
// UMaterialExpressionGIReplace, UMaterialExpressionConstant3Vector
// (UE 5.0.3 Materials/MaterialExpression*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" -> 1 match each for PrecomputedAOMask, LightmapUVs and
//     GIReplace.
//   * ForgeMind.SpkTool "translate" on the three B-side DSL blocks below -> 0 diagnostics.
//   * What this doc already marks as covered, and what is left: its own header flags
//     WorldPosition, ObjectBounds, LightmassReplace and ShadingPathSwitch as covered by
//     earlier cases (No. 81, No. 104, No. 112 and No. 97), and LightmapUVs is listed in the
//     "misc math" doc's header without any question building it there - so question 2 here
//     is its first transcription. Nothing duplicates an existing question.
//   * Engine facts (the engine form wins over the doc wording, spec section 8):
//       - PrecomputedAOMask and LightmapUVs take no input at all
//         (MaterialExpressionPrecomputedAOMask.h, MaterialExpressionLightmapUVs.h) - they are
//         pure readers, so each question wires only their output.
//       - AmbientOcclusion is an active surface output in this project (no forward-shading or
//         mobile override in the project's Config), so the AO pin the doc asks for is the one
//         the bridge's IsMaterialOutputActive gate accepts rather than refuses - the check that
//         No. 89 records for outputs a domain ignores.
//       - GIReplace declares three inputs, Default, StaticIndirect and DynamicIndirect, and its
//         Compile refuses the node without Default while letting either GI pin fall back to
//         Default (MaterialExpressions.cpp, UMaterialExpressionGIReplace::Compile). The doc names
//         one "GIReplace" value; the engine has two GI pins, so both take the doc's blue and the
//         question is unchanged in intent.
//       - The doc's [Const3(...)] attribute form and its GIReplace(Default:, GIReplace:) call
//         form are not the material DSL surface (see the No. 75 note); the case uses
//         new Constant3Vector(...) and new Node { Pin = Source }.
//   * Asset names Mat_PAO1_* / Mat_LMUV1_* / Mat_GIRep1_* occur in no existing case or baseline.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// Each question carries three: the A asset's self baseline, the B asset's self baseline, and one
// A/B cross-channel parity read taken after B is saved. A baseline freezes only its own channel's
// graph, so only the parity read asks whether the step commands and the DSL built the same graph.
// Questions 1 and 2 are single nodes with no inputs, so their snapshot follows the output-link check;
// only question 3 has wires to assert first. The reader emits the Constant family's value, so question
// 3's baseline also freezes which colour lands on which GI pin: Default carries red and both GI pins
// carry the doc's blue, and since the engine lets either GI pin fall back to Default, swapping those
// two would be a silently different material that no count-based check notices.
// Coverage is the step commands' business flags, the read-back count of the named expressions, the
// root output link, the GIReplace input wires of question 3, plus this snapshot layer.
// =========================================================================

public sealed class Material_MiscTwo : ITestCase
{
    public string Name => "Material Misc Two (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 125;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_PrecomputedAOMask(ctx);
        BuildQ2_LightmapUVs(ctx);
        BuildQ3_GIReplace(ctx);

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

    private static string Color3(TestContext ctx, string path, string constant)
        => Add(ctx, path, "Constant3Vector", ("constant", constant));

    // =====================================================================
    // Q1: PrecomputedAOMask -> AmbientOcclusion
    // =====================================================================

    private static void BuildQ1_PrecomputedAOMask(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Mat_PAO1_A";
        Create(ctx, a1);
        string ao = Add(ctx, a1, "PrecomputedAOMask");

        Link(ctx, a1, ao, "Material", "AmbientOcclusion");
        Finish(ctx, a1);
        ExpectExpressions(ctx, a1, ("MaterialExpressionPrecomputedAOMask", 1));
        ExpectOutputLink(ctx, a1, "AmbientOcclusion", "MaterialExpressionPrecomputedAOMask");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL in the documented material syntax --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_PAO1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }), "saved", "save_asset Mat_PAO1_B");
        ExpectExpressions(ctx, b1, ("MaterialExpressionPrecomputedAOMask", 1));
        ExpectOutputLink(ctx, b1, "AmbientOcclusion", "MaterialExpressionPrecomputedAOMask");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q2: LightmapUVs -> BaseColor
    // =====================================================================

    private static void BuildQ2_LightmapUVs(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Mat_LMUV1_A";
        Create(ctx, a2);
        string uv = Add(ctx, a2, "LightmapUVs");

        Link(ctx, a2, uv, "Material", "BaseColor");
        Finish(ctx, a2);
        ExpectExpressions(ctx, a2, ("MaterialExpressionLightmapUVs", 1));
        ExpectOutputLink(ctx, a2, "BaseColor", "MaterialExpressionLightmapUVs");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b2 = "/Game/Tests/UE5_0/Mat_LMUV1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }), "saved", "save_asset Mat_LMUV1_B");
        ExpectExpressions(ctx, b2, ("MaterialExpressionLightmapUVs", 1));
        ExpectOutputLink(ctx, b2, "BaseColor", "MaterialExpressionLightmapUVs");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b2);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a2, b2);   // A/B parity (B saved above)
    }

    // =====================================================================
    // Q3: GIReplace(Default = red, StaticIndirect = DynamicIndirect = blue) -> BaseColor
    // =====================================================================

    private static void BuildQ3_GIReplace(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Mat_GIRep1_A";
        Create(ctx, a3);
        string red = Color3(ctx, a3, "(R=1,G=0,B=0)");
        string blue = Color3(ctx, a3, "(R=0,G=0,B=1)");
        string gi = Add(ctx, a3, "GIReplace");

        Link(ctx, a3, red, gi, "Default");
        Link(ctx, a3, blue, gi, "StaticIndirect");
        Link(ctx, a3, blue, gi, "DynamicIndirect");
        Link(ctx, a3, gi, "Material", "BaseColor");
        Finish(ctx, a3);
        ExpectExpressions(ctx, a3,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionGIReplace", 1));
        ExpectOutputLink(ctx, a3, "BaseColor", "MaterialExpressionGIReplace");
        ExpectExpressionInputLinks(ctx, a3, "MaterialExpressionGIReplace",
            "Default", "StaticIndirect", "DynamicIndirect");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b3 = "/Game/Tests/UE5_0/Mat_GIRep1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }), "saved", "save_asset Mat_GIRep1_B");
        ExpectExpressions(ctx, b3,
            ("MaterialExpressionConstant3Vector", 2),
            ("MaterialExpressionGIReplace", 1));
        ExpectOutputLink(ctx, b3, "BaseColor", "MaterialExpressionGIReplace");
        ExpectExpressionInputLinks(ctx, b3, "MaterialExpressionGIReplace",
            "Default", "StaticIndirect", "DynamicIndirect");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b3);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a3, b3);   // A/B parity (B saved above)
    }
}
