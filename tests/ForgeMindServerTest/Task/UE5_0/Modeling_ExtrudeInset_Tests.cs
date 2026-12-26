// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface extrude and inset (UE 5.0). Extrude(Faces, Depth, On)
// and Inset(Faces, Amount, Depth=0, On) are 1:1 with Sculta; Faces is the
// closed selector set top/bottom/sides/all. A side = MCP steps, B side = DSL,
// compared at canonical IR. Legacy loop_cut/bridge are not part of this set.
public sealed class Modeling_ExtrudeInset : ITestCase
{
    public string Name => "Modeling Extrude & Inset (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 218;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_ExtrudeFaces(ctx);
        BuildQ2_InsetDoor(ctx);
        BuildQ3_InsetColumnChain(ctx);
        BuildQ4_ExtrudeThenCut(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_ExtrudeFaces(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ext_Face_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Housing", new { size = new double[] { 100, 100, 20 }, name = "Housing" });
        AddModelingStep(ctx, a, "extrude", null, new { faces = "top", depth = 20, on = "Housing" });
        // The Faces selector domain (top/bottom/sides/all) is preserved
        // verbatim. Extrude grows in place on the On part and adds no part
        // name to the exported set.
        const string b = "/Game/Tests/UE5_0/HS_Ext_Face_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ext_Face_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_InsetDoor(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ins_Door_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Leaf", new { size = new double[] { 90, 6, 200 }, name = "Leaf" });
        AddModelingStep(ctx, a, "inset", null, new { faces = "sides", amount = 1.5, depth = 0, on = "Leaf" });
        // Amount (inset distance) and Depth (recess depth) are independent
        // Sculta inset parameters. Depth=0 is written explicitly and the
        // floating point 1.5 is carried into the IR unchanged.
        const string b = "/Game/Tests/UE5_0/HS_Ins_Door_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ins_Door_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_InsetColumnChain(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ins_Column_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "cylinder", "Column", new { radius = 40, height = 300, segments = 16, name = "Column" });
        AddModelingStep(ctx, a, "inset", null, new { faces = "sides", amount = 2, on = "Column" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 1, segments = 2, on = "Column" });
        AddModelingStep(ctx, a, "unwrap", null, new { angle = 45, on = "Column" });
        AddModelingStep(ctx, a, "mat", "stone", new { name = "stone", color = new double[] { 0.6, 0.58, 0.55 }, roughness = 0.7, on = "Column" });
        const string b = "/Game/Tests/UE5_0/HS_Ins_Column_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ins_Column_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
        // The legacy loop_cut is gone: segmented structure comes from the
        // multi-segment Inset output and Subsurf. Removing Inset leaves a
        // different IR because the step count takes part in the comparison.
        const string noInset = "/Game/Tests/UE5_0/HS_Ins_Column_A_no_inset";
        ApplyModelingCreate(ctx, noInset, Array.Empty<object>(), null);
        AddModelingStep(ctx, noInset, "cylinder", "Column", new { radius = 40, height = 300, segments = 16, name = "Column" });
        AddModelingStep(ctx, noInset, "bevel", null, new { edges = "all", width = 1, segments = 2, on = "Column" });
        AddModelingStep(ctx, noInset, "unwrap", null, new { angle = 45, on = "Column" });
        AddModelingStep(ctx, noInset, "mat", "stone", new { name = "stone", color = new double[] { 0.6, 0.58, 0.55 }, roughness = 0.7, on = "Column" });
        ctx.AssertTrue(NormalizedModelingGraphText(ctx, a) != NormalizedModelingGraphText(ctx, noInset),
            "Dropping the Inset step must change the canonical IR (step count is significant)");
        VerifyIrSnapshot(ctx, noInset);
    }

    private static void BuildQ4_ExtrudeThenCut(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ext_Order_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Housing", new { size = new double[] { 100, 100, 20 }, name = "Housing" });
        AddModelingStep(ctx, a, "extrude", null, new { faces = "top", depth = 20, on = "Housing" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 2, segments = 2, on = "Housing" });
        AddModelingStep(ctx, a, "cylinder", "_Hole", new { radius = 10, height = 80, segments = 12, name = "_Hole", location = new double[] { 0, 0, 40 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Hole", on = "Housing" });
        // Extrude/Inset modify the On part itself; no executor-private
        // intermediate name is produced. The temporal dependency (extrude
        // before bevel) is expressed by statement order.
        const string b = "/Game/Tests/UE5_0/HS_Ext_Order_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ext_Order_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
