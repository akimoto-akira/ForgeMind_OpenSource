// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface curves and sweep (UE 5.0). Bezier / Nurbs produce
// named paths, not geometry parts; Sweep consumes a path and produces a named
// part. The doc's Bspline alias pin is recorded in English below because the
// bounded DSL vocabulary has no Bspline statement: a Bspline(...) control
// asset cannot be declared, so the alias claim is left to visual review
// instead of being silently faked as a second IR form.
public sealed class Modeling_CurveSweep : ITestCase
{
    public string Name => "Modeling Curve & Sweep (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 221;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_BezierPath(ctx);
        BuildQ2_NurbsWeights(ctx);
        BuildQ3_Sweep(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_BezierPath(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Crv_Bezier_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "bezier", "Spine", new
        {
            name = "Spine",
            points = new[]
            {
                new double[] { -200, 0, 20 }, new double[] { -100, 20, 30 },
                new double[] { 0, 0, 40 }, new double[] { 100, -20, 30 },
                new double[] { 200, 0, 20 },
            },
            segs = 24,
        });
        AddModelingStep(ctx, a, "tube", "SpineTube", new { path = "Spine", radius = 4, name = "SpineTube" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "graph" }), "success", "get_asset_ir graph HS_Crv_Bezier_A");
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Crv_Bezier_A");
        // Bezier is a 3D named path (Sculta bezier([(x,y,z),...], segs=24));
        // it emits no geometry part named Spine, so a Tube consumes the path
        // to realize visible geometry (SpineTube). Segs=24 is explicit.
        const string b = "/Game/Tests/UE5_0/HS_Crv_Bezier_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Crv_Bezier_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_NurbsWeights(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Crv_Nurbs_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "nurbs", "Rail", new
        {
            name = "Rail",
            points = new[]
            {
                new double[] { -100, 0, 0 }, new double[] { -50, 30, 10 },
                new double[] { 0, 0, 30 }, new double[] { 50, 30, 10 },
                new double[] { 100, 0, 0 },
            },
            degree = 3,
            segs = 32,
            weights = new double[] { 1, 1, 2, 1, 1 },
        });
        AddModelingStep(ctx, a, "tube", "RailTube", new { path = "Rail", radius = 5, name = "RailTube" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Crv_Nurbs_A");
        // Clamped Cox-de Boor NURBS; Degree=3 is made explicit. The doc's
        // Bspline(...) alias is declared to lower to the identical IR, but the
        // bounded DSL exposes no Bspline statement, so no alias asset is built.
        const string b = "/Game/Tests/UE5_0/HS_Crv_Nurbs_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Crv_Nurbs_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_Sweep(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Crv_Sweep_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "bezier", "Spine", new
        {
            name = "Spine",
            points = new[]
            {
                new double[] { -200, 0, 20 }, new double[] { -100, 20, 30 },
                new double[] { 0, 0, 40 }, new double[] { 100, -20, 30 },
                new double[] { 200, 0, 20 },
            },
            segs = 24,
        });
        AddModelingStep(ctx, a, "sweep", "Trim", new
        {
            profile = new[]
            {
                new double[] { -5, -5 }, new double[] { 5, -5 },
                new double[] { 5, 5 }, new double[] { -5, 5 },
            },
            path = "Spine",
            scale_end = 0.6,
            twist = 15,
            closed = false,
        });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Crv_Sweep_A");
        // Sweep produces a geometry part (Trim enters the part set), unlike
        // Bezier which emits only a path. ScaleEnd / Twist / Closed are
        // explicit. The DSL names Trim at step level; the bridge op whitelist
        // does not list name for sweep, so that declaration is copied as
        // written and any gap is surfaced by the A/B assertion.
        const string b = "/Game/Tests/UE5_0/HS_Crv_Sweep_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Crv_Sweep_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
