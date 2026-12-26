// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface deform and solidify (UE 5.0). Deform carries the five
// Sculta forms (bend / twist / taper / curve / lattice) with explicit params;
// Solidify stays distinct from Shell. A side = MCP step commands, B side = DSL.
// Both are compared at canonical graph IR; font/curve realization is the
// executor's job and never enters IR.
public sealed class Modeling_Deform : ITestCase
{
    public string Name => "Modeling Deform (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 220;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_BasicThreeForms(ctx);
        BuildQ2_Curve(ctx);
        BuildQ3_Lattice(ctx);
        BuildQ4_Solidify(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_BasicThreeForms(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Def_Basic_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Beam", new { size = new double[] { 200, 20, 10 }, name = "Beam" });
        AddModelingStep(ctx, a, "deform", null, new { type = "bend", axis = "x", angle = 30, subdivs = 0, on = "Beam" });
        AddModelingStep(ctx, a, "cylinder", "Col", new { radius = 20, height = 100, segments = 16, name = "Col" });
        AddModelingStep(ctx, a, "deform", null, new { type = "taper", axis = "z", factor = 0.5, subdivs = 0, on = "Col" });
        AddModelingStep(ctx, a, "box", "Slab", new { size = new double[] { 100, 100, 10 }, name = "Slab" });
        AddModelingStep(ctx, a, "deform", null, new { type = "twist", axis = "z", angle = 45, subdivs = 2, on = "Slab" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Def_Basic_A");
        // Bend / twist use Angle, taper uses Factor; the three parameter sets
        // stay independent. Subdivs=0 is explicit (automatic subdivision is a
        // declared part of the step, never injected by the executor). The MCP
        // side spells Axis lower case while the DSL declares upper case; both
        // are copied as written so the A/B assertion exposes the difference.
        const string b = "/Game/Tests/UE5_0/HS_Def_Basic_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Def_Basic_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_Curve(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Def_Curve_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "bezier", "Spine", new
        {
            name = "Spine",
            points = new[] { new double[] { -100, 0, 0 }, new double[] { 0, 20, 20 }, new double[] { 100, 0, 0 } },
            segs = 24,
        });
        AddModelingStep(ctx, a, "box", "Strip", new { size = new double[] { 40, 10, 4 }, name = "Strip" });
        AddModelingStep(ctx, a, "deform", null, new { type = "curve", path = "Spine", axis = "x", on = "Strip" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "graph" }), "success", "get_asset_ir graph HS_Def_Curve_A");
        // Curve deform consumes a named path through parallel transport, the
        // same reference chain used by Tube and Sweep. The MCP side spells
        // Axis lower case while the DSL declares upper case; both are kept.
        const string b = "/Game/Tests/UE5_0/HS_Def_Curve_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Def_Curve_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_Lattice(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Def_Lattice_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Panel", new { size = new double[] { 100, 100, 20 }, name = "Panel" });
        AddModelingStep(ctx, a, "deform", null, new
        {
            type = "lattice",
            corners = new[]
            {
                new double[] { -60, -60, -10 }, new double[] { 60, -60, -10 },
                new double[] { -60, 60, -10 }, new double[] { 60, 60, -10 },
                new double[] { -60, -60, 30 }, new double[] { 70, -60, 30 },
                new double[] { -60, 70, 30 }, new double[] { 60, 60, 30 },
            },
            on = "Panel",
        });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Def_Lattice_A");
        // Corners is an 8-point trilinear FFD cage in (x,y,z) order
        // 000,100,010,110,001,101,011,111; every point is compared verbatim.
        const string b = "/Game/Tests/UE5_0/HS_Def_Lattice_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Def_Lattice_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_Solidify(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Def_Solid_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Ground", new { size = new double[] { 200, 200, 10 }, name = "Ground" });
        AddModelingStep(ctx, a, "solidify", null, new { thickness = 10, offset = -1.0, open_top = false, on = "Ground" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Def_Solid_A");
        // Offset=-1.0 and OpenTop=false are explicit Sculta defaults; Solidify
        // is a different op from Shell and the two IRs are not interchangeable.
        // Concave-side thickening direction is left to user visual review.
        const string b = "/Game/Tests/UE5_0/HS_Def_Solid_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Def_Solid_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
