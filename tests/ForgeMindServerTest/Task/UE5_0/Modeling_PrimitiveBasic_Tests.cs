// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface primitives / basic bodies (UE 5.0). The instruction set
// is a 1:1 replica of Sculta: A side uses snake_case op names, B side PascalCase
// declarations, and both are compared at canonical IR. Ops without a UE primitive
// tool fail E015 as written; the IR-level A/B assertion is unaffected.
public sealed class Modeling_PrimitiveBasic : ITestCase
{
    public string Name => "Modeling Primitive Basics (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 209;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Box(ctx);
        BuildQ2_Cylinder(ctx);
        BuildQ3_ConeSphereIco(ctx);
        BuildQ4_TorusPipe(ctx);
        BuildQ5_CommonParams(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Box(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Box_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Base", new { size = new double[] { 100, 100, 100 }, name = "Base" });
        // Box(Size:) mirrors Sculta box(sx,sy,sz); IR op stays snake_case "box".
        const string b = "/Game/Tests/UE5_0/HS_Prim_Box_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Box_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_Cylinder(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Cyl_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "cylinder", "Post", new { radius = 50, height = 200, segments = 12, name = "Post" });
        AddModelingStep(ctx, a, "cylinder", "Rod", new { radius = 20, height = 80, name = "Rod" });
        // First cylinder pins segments=12; the second leaves segments unstated,
        // so both sides must agree on whether the Sculta default 32 is emitted.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Cyl_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Cyl_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_ConeSphereIco(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Cone_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "cone", "Cap", new { r0 = 30, r1 = 0, height = 80, segments = 16, name = "Cap" });
        AddModelingStep(ctx, a, "sphere", "Knob", new { radius = 25, name = "Knob" });
        AddModelingStep(ctx, a, "icosphere", "Ico", new { radius = 25, subdiv = 2, name = "Ico" });
        // Parameter families: cone r0/r1/height, sphere radius, icosphere
        // radius/subdiv. R0/R1 are the direct Sculta cone(r0,r1,...) spelling.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Cone_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Cone_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_TorusPipe(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Torus_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "torus", "Ring", new { radius = 40, tube = 10, segments = 32, rings = 16, name = "Ring" });
        AddModelingStep(ctx, a, "pipe", "Sleeve", new { outer_radius = 30, inner_radius = 20, height = 60, name = "Sleeve" });
        // Torus(Radius, Tube) aligns with Sculta torus(R,r); pipe with pipe(ro,ri,h).
        const string b = "/Game/Tests/UE5_0/HS_Prim_Torus_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Torus_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ5_CommonParams(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_At_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Post", new { size = new double[] { 20, 20, 40 }, name = "Post", location = new double[] { -90, 0, 20 } });
        AddModelingStep(ctx, a, "cylinder", "Pin", new { radius = 5, height = 40, z0 = 0, name = "Pin" });
        AddModelingStep(ctx, a, "sphere", "Ball", new { radius = 10, name = "Ball", location = new double[] { 50, 0, 60 }, rotation = new double[] { 0, 0, 15 } });
        // Location/Z0/Rotation mirror Sculta at=/z0=/rot=; z0 and location.z
        // normalise to the same canonical IR without both surviving side by side.
        const string b = "/Game/Tests/UE5_0/HS_Prim_At_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_At_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
