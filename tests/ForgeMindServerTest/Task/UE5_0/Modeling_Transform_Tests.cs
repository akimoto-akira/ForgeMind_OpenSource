// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface transforms (UE 5.0). Move / Rot / Scale are three
// independent 1:1 Sculta instructions, not one composite Transform. Primitive
// Location / Rotation place a part at creation; pipeline Move / Rot modify an
// already-built part. Step order is semantic and never merged or deduped.
public sealed class Modeling_Transform : ITestCase
{
    public string Name => "Modeling Transform (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 214;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Move(ctx);
        BuildQ2_RotScale(ctx);
        BuildQ3_OrderSemantics(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Move(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Mv_Move_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Box", new { size = new double[] { 100, 100, 100 }, name = "Box" });
        AddModelingStep(ctx, a, "move", null, new { x = 50, y = 0, z = 25, on = "Box" });
        // Move(X:,Y:,Z:) maps Sculta move(x,y,z) positional form; default
        // zeros are explicit. Move is a pipeline step, a different IR field
        // from a primitive's Location creation parameter.
        const string b = "/Game/Tests/UE5_0/HS_Mv_Move_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Mv_Move_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_RotScale(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Mv_RotScale_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "cylinder", "Col", new { radius = 10, height = 100, segments = 16, name = "Col" });
        AddModelingStep(ctx, a, "rot", null, new { rx = 90, ry = 0, rz = 0, on = "Col" });
        AddModelingStep(ctx, a, "scale", null, new { sx = 2, sy = 2, sz = 1, on = "Col" });
        // Rot angles are in degrees (Sculta). Rotation is about X so the Z-
        // aligned cylinder visibly tips over; spinning about Z is invisible
        // on a rotationally symmetric body. The three transform instructions
        // are never merged or deduped: the ordered operation pipeline is part
        // of the canonical IR and of the A/B comparison.
        const string b = "/Game/Tests/UE5_0/HS_Mv_RotScale_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Mv_RotScale_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_OrderSemantics(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Mv_Order_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Body", new { size = new double[] { 100, 100, 100 }, name = "Body" });
        AddModelingStep(ctx, a, "box", "_Cut", new { size = new double[] { 40, 40, 40 }, name = "_Cut", location = new double[] { 120, 0, 0 } });
        AddModelingStep(ctx, a, "move", null, new { x = -120, y = 0, z = 0, on = "_Cut" });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Cut", on = "Body" });
        // The tool is moved inside the body before the boolean. The doc also
        // requires the reversed declaration (move after cut) as a contrast
        // asset: the two IRs must be non-equivalent because step order is
        // semantic and the executor must not introduce implicit ordering.
        const string reversed = "/Game/Tests/UE5_0/HS_Mv_Order_A_reversed";
        ApplyModelingCreate(ctx, reversed, Array.Empty<object>(), null);
        AddModelingStep(ctx, reversed, "box", "Body", new { size = new double[] { 100, 100, 100 }, name = "Body" });
        AddModelingStep(ctx, reversed, "box", "_Cut", new { size = new double[] { 40, 40, 40 }, name = "_Cut", location = new double[] { 120, 0, 0 } });
        AddModelingStep(ctx, reversed, "cut", null, new { target = "_Cut", on = "Body" });
        AddModelingStep(ctx, reversed, "move", null, new { x = -120, y = 0, z = 0, on = "_Cut" });
        const string b = "/Game/Tests/UE5_0/HS_Mv_Order_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Mv_Order_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
        ctx.AssertTrue(NormalizedModelingGraphText(ctx, a) != NormalizedModelingGraphText(ctx, reversed),
            "move-before-cut and cut-before-move must produce different canonical IR (step order is semantic)");
        VerifyIrSnapshot(ctx, reversed);
    }
}
