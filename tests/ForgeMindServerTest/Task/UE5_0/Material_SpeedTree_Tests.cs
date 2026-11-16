// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 108 - Material Speed Tree (UE 5.0)
//        - from the UE 5.0 material task doc "material - speed tree"
//          (Tasks material group; the doc file name is the Chinese phrase for
//          "material - speed tree decal", which cannot be written in source)
//
// UMaterialExpressionSpeedTree (UE 5.0.3 Materials/MaterialExpressionSpeedTree.h).
//
// Verification chain (spec section 6, done before writing):
//   * ForgeMind.SpkTool "class" MaterialExpressionSpeedTree -> 1 match.
//   * ForgeMind.SpkTool "translate" on the B-side DSL below -> 0 diagnostics; the
//     emitted IR carries exactly MaterialExpressionSpeedTree.
//   * Header facts (the engine form wins over the doc wording):
//       - ESpeedTreeLODType declares STLOD_Pop / STLOD_Smooth only; the doc's
//         "SpeedTree_LOD" is not an enum value. The constructor already sets
//         LODType = STLOD_Pop (MaterialExpressions.cpp:18292-18296), so both channels
//         write that real name and keep the doc's intent of choosing an LOD type.
//       - GeometryInput / WindInput / LODInput / ExtraBendWS are all declared
//         RequiredInput = "false" (MaterialExpressionSpeedTree.h:45-55); Compile falls
//         back to the GeometryType / WindType / LODType constants when they are unwired
//         (MaterialExpressions.cpp:18306-18311), so the doc's "hook up Billboard/Geometry
//         inputs" is satisfied by the engine's defaults on both channels.
//       - The node declares no named output; UMaterialExpression's constructor seeds the
//         single blank output (MaterialExpressions.cpp:697-707). The doc's ".Color" read
//         therefore lands on the DSL swizzle table's Color entry -> output index 0, the
//         same output the A side asks for with an empty fromPin.
//   * Asset names Mat_SpeedTree1_* occur in no existing case or baseline. The doc's
//     change log removed its questions 2 and 3 (they shared Mat_Decal1_*/Mat_Decal2_*
//     with the already transcribed No. 84), so only question 1 is transcribed here.
//
// Engine-stage ruling (spec section 6):
//   FHLSLMaterialTranslator::SpeedTree returns NonVertexShaderExpressionError() when
//   ShaderFrequency != SF_Vertex (HLSLMaterialTranslator.cpp:10417-10420), while
//   MP_BaseColor is a pixel-stage property (MaterialShared.cpp:4512). Run 20261108_1020
//   surfaced the engine's own wording - "Invalid node used in pixel/hull/domain shader
//   input!" - when the node was wired straight to BaseColor as the doc first asked. The
//   user ruled to change the target to a vertex-stage pin, so both channels now feed
//   WorldPositionOffset. MP_WorldPositionOffset is registered SF_Vertex
//   (MaterialShared.cpp:4516) and SetMaterialProperty derives the compile stage from the
//   property (HLSLMaterialTranslator.cpp:3396-3408), so the node is compiled in SF_Vertex
//   and the guard passes. This is the same vertex-stage direction No. 104 question 3
//   uses, which passed the same full run. No node is added and no assertion is skipped.
//
// IR snapshot (VerifyIrSnapshot) - the mis-touch comparison - is inserted here on the user's
// naming of this file (collaboration spec section 9: only once the user points at the file).
// The single transcribed question carries three: the A asset's self baseline, the B asset's
// self baseline, and one A/B cross-channel parity read taken after B is saved. A baseline
// freezes only its own channel's graph, so only the parity read asks whether the step commands
// and the DSL built the same graph. Coverage is the step commands' business flags, the read-back
// count of the named expression, the engine-stage ruling above, plus this snapshot layer.
// =========================================================================

public sealed class Material_SpeedTree : ITestCase
{
    public string Name => "Material Speed Tree (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 108;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_SpeedTreeWpo(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: SpeedTree -> WorldPositionOffset
    // =====================================================================

    private static void BuildQ1_SpeedTreeWpo(TestContext ctx)
    {
        // -- A-side: MCP step commands (per task spec) --
        const string a1 = "/Game/Tests/UE5_0/Mat_SpeedTree1_A";

        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = a1,
            domain = "Surface",
            blendMode = "Opaque",
        }), "created", "create_material Mat_SpeedTree1_A");

        string speedTreeId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = a1,
            expressionClass = "MaterialExpressionSpeedTree",
            LODType = "STLOD_Pop",
        }), "add MaterialExpressionSpeedTree(LODType=STLOD_Pop)");

        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = a1,
            fromExpression = speedTreeId,
            fromPin = "",
            toExpression = "Material",
            toPin = "WorldPositionOffset",
        }), "connected", "connect SpeedTree -> Material.WorldPositionOffset");

        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = a1 }),
            "compiled", "compile_material Mat_SpeedTree1_A");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = a1 }),
            "saved", "save_asset Mat_SpeedTree1_A");
        ExpectExpressions(ctx, a1, ("MaterialExpressionSpeedTree", 1));
        ExpectOutputLink(ctx, a1, "WorldPositionOffset", "MaterialExpressionSpeedTree");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1);   // A-side self baseline

        // -- B-side: DSL --
        ApplyDsl(ctx, "");
        const string b1 = "/Game/Tests/UE5_0/Mat_SpeedTree1_B";
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Mat_SpeedTree1_B");
        ExpectExpressions(ctx, b1, ("MaterialExpressionSpeedTree", 1));
        ExpectOutputLink(ctx, b1, "WorldPositionOffset", "MaterialExpressionSpeedTree");
        BlueprintTestHelper.VerifyIrSnapshot(ctx, b1);       // B-side self baseline
        BlueprintTestHelper.VerifyIrSnapshot(ctx, a1, b1);   // A/B parity (B saved above)
    }
}
