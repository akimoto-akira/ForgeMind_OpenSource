// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface mirror (UE 5.0). Mirror(Axis, On) is 1:1 with
// Sculta mirror(x|y|z): an axial symmetric copy merged into the On part.
// A side = MCP step commands; B side = DSL; both are compared at canonical
// IR. Inst is a separate statement and is asserted not to be equivalent.
public sealed class Modeling_Mirror : ITestCase
{
    public string Name => "Modeling Mirror (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 216;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_SingleAxis(ctx);
        BuildQ2_AxisVariants(ctx);
        BuildQ3_MirrorVsInst(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_SingleAxis(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Mir_Basic_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Wing", new { size = new double[] { 40, 20, 60 }, name = "Wing", location = new double[] { 50, 0, 30 } });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "x", on = "Wing" });
        // Mirror merges its result into the On part and creates no new part
        // name. The mirror-center convention is fixed by one executor version.
        const string b = "/Game/Tests/UE5_0/HS_Mir_Basic_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Mir_Basic_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_AxisVariants(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Mir_Axis_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "WallHalf", new { size = new double[] { 1000, 20, 250 }, name = "WallHalf", location = new double[] { 0, -200, 125 } });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "WallHalf" });
        AddModelingStep(ctx, a, "cylinder", "Dome", new { radius = 15, height = 50, name = "Dome", location = new double[] { 0, 0, 150 } });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "z", on = "Dome" });
        // The two mirror axes are compared parameter by parameter; a mirrored
        // part name remains referencable by later steps.
        const string b = "/Game/Tests/UE5_0/HS_Mir_Axis_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Mir_Axis_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_MirrorVsInst(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Mir_VsInst_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "EdgeL", new { size = new double[] { 4, 4, 180 }, name = "EdgeL", location = new double[] { -40, 0, 0 } });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "x", on = "EdgeL" });
        const string b = "/Game/Tests/UE5_0/HS_Mir_VsInst_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Mir_VsInst_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
        // The Inst contrast asset expresses the same symmetry with a shared
        // prototype and an independent transform. Mirror instead merges
        // geometry into the part. The two IRs must stay non-equivalent: the
        // executor must not silently implement one as the other.
        const string inst = "/Game/Tests/UE5_0/HS_Mir_VsInst_Inst_A";
        ApplyModelingCreate(ctx, inst, Array.Empty<object>(), null);
        AddModelingStep(ctx, inst, "box", "EdgeL", new { size = new double[] { 4, 4, 180 }, name = "EdgeL", location = new double[] { -40, 0, 0 } });
        AddModelingStep(ctx, inst, "inst", null, new { proto = "EdgeL", at = new double[] { 40, 0, 0 } });
        ctx.AssertTrue(NormalizedModelingGraphText(ctx, a) != NormalizedModelingGraphText(ctx, inst),
            "Mirror and Inst must stay non-equivalent in canonical IR");
        VerifyIrSnapshot(ctx, inst);
    }
}
