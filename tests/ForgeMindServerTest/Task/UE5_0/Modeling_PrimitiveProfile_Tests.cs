// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface profile-driven primitives (UE 5.0). Revolve /
// Extrude2D / Loft / Sheet are 1:1 with Sculta; profiles are literal point
// tables, not free scripts. Ops with no UE counterpart fail E015 as written;
// the IR-level A/B assertion is unaffected.
public sealed class Modeling_PrimitiveProfile : ITestCase
{
    public string Name => "Modeling Primitive Profile (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 211;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Revolve(ctx);
        BuildQ2_Extrude2D(ctx);
        BuildQ3_Loft(ctx);
        BuildQ4_Sheet(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Revolve(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Rev_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "revolve", "Vase", new { profile = new[] { new double[] { 20, 0 }, new double[] { 20, 60 }, new double[] { 12, 80 }, new double[] { 0, 80 } }, segments = 32, name = "Vase" });
        // Sculta open rev profiles auto-close at r=0; the first/last r,z pair
        // repeats to form the loop. Every profile point participates in A/B.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Rev_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Rev_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_Extrude2D(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Ext2D_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "extrude2d", "Plate", new { outer = new[] { new double[] { -50, -50 }, new double[] { 50, -50 }, new double[] { 50, 50 }, new double[] { -50, 50 } }, z0 = 0, z1 = 20, holes = new[] { new[] { new double[] { -20, -20 }, new double[] { 20, -20 }, new double[] { 20, 20 }, new double[] { -20, 20 } } }, name = "Plate" });
        // Hole-bearing extrusion is 1:1 with Sculta extrude2d(holes=). The
        // equivalent boolean path (a Cut tool carving the hole) is a DIFFERENT
        // statement combination in IR, so the two are not equivalent. Empty
        // holes are made explicit as an empty list.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Ext2D_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Ext2D_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_Loft(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Loft_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "loft", "Hopper", new { sections = new object[] { new object[] { 0, new[] { new double[] { -40, -40 }, new double[] { 40, -40 }, new double[] { 40, 40 }, new double[] { -40, 40 } } }, new object[] { 60, new[] { new double[] { -20, -20 }, new double[] { 20, -20 }, new double[] { 20, 20 }, new double[] { -20, 20 } } } }, t = 0, name = "Hopper" });
        // Sculta loft segment range is 8..128. Each section pair is (z, point
        // table); every section and the segments parameter participate in A/B.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Loft_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Loft_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_Sheet(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Sheet_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "sheet", "Ground", new { grid = new[] { new[] { new double[] { -1000, -1000, 0 }, new double[] { 1000, -1000, 0 }, new double[] { 1000, 1000, 0 }, new double[] { -1000, 1000, 0 } } }, t = 10, closed = true, name = "Ground" });
        // Example 6 uses Sheet with Collision="none", but this DSL declaration
        // carries no settings, so no asset settings are passed on the A side.
        // Open (closed=false) and closed sheets are distinguishable in IR.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Sheet_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Sheet_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
