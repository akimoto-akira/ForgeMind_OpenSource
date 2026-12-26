// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface spatial constraints (UE 5.0). Align / OnBase /
// AlignZ0 are 1:1 with Sculta align(x|y|z,min|center|max,val) / on(base) /
// align_z0(z). A side = MCP step commands; B side = DSL; both are compared
// at canonical IR. OnBase maps to the on_base op, AlignZ0 to align_z0.
public sealed class Modeling_SpaceConstraint : ITestCase
{
    public string Name => "Modeling Space Constraint (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 215;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Align(ctx);
        BuildQ2_OnBase(ctx);
        BuildQ3_AlignZ0(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Align(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Cst_Align_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Box", new { size = new double[] { 100, 100, 100 }, name = "Box" });
        AddModelingStep(ctx, a, "align", null, new { axis = "z", mode = "min", value = 0, on = "Box" });
        AddModelingStep(ctx, a, "align", null, new { axis = "x", mode = "center", value = 0, on = "Box" });
        // The closed mode domain (min/center/max) selects which end of the
        // part bounding box is aligned. Align translates the whole part;
        // it never changes the part's geometry size.
        const string b = "/Game/Tests/UE5_0/HS_Cst_Align_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Cst_Align_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_OnBase(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Cst_OnBase_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Desk", new { size = new double[] { 200, 100, 20 }, name = "Desk" });
        AddModelingStep(ctx, a, "cylinder", "Cup", new { radius = 10, height = 30, segments = 16, name = "Cup", location = new double[] { 0, 0, 40 } });
        AddModelingStep(ctx, a, "on_base", null, new { @base = "Desk", on = "Cup" });
        // OnBase is a relational placement: the part bottom (bounding-box
        // min_z) is moved onto the base top (bounding-box max_z). The DSL
        // statement name maps to the on_base IR op; base/on both take part
        // in the A/B comparison.
        const string b = "/Game/Tests/UE5_0/HS_Cst_OnBase_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Cst_OnBase_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_AlignZ0(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Cst_Z0_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Box", new { size = new double[] { 100, 100, 100 }, name = "Box", location = new double[] { 0, 0, 150 } });
        AddModelingStep(ctx, a, "align_z0", null, new { z = 0, on = "Box" });
        const string b = "/Game/Tests/UE5_0/HS_Cst_Z0_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Cst_Z0_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
        // AlignZ0(Z: 0) and Align(Axis: "Z", Mode: "min", Value: 0) share the
        // same visible effect but are two different statements. Their IR must
        // stay non-equivalent: the executor must not normalize one into the
        // other ("declared semantics" pin).
        const string minVariant = "/Game/Tests/UE5_0/HS_Cst_Z0_A_min";
        ApplyModelingCreate(ctx, minVariant, Array.Empty<object>(), null);
        AddModelingStep(ctx, minVariant, "box", "Box", new { size = new double[] { 100, 100, 100 }, name = "Box", location = new double[] { 0, 0, 150 } });
        AddModelingStep(ctx, minVariant, "align", null, new { axis = "z", mode = "min", value = 0, on = "Box" });
        ctx.AssertTrue(NormalizedModelingGraphText(ctx, a) != NormalizedModelingGraphText(ctx, minVariant),
            "AlignZ0(Z: 0) and Align(Z, min, 0) must not be equivalent in canonical IR");
        VerifyIrSnapshot(ctx, minVariant);
    }
}
