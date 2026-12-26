// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface modeling UV & normals (UE 5.0). 1:1 Sculta op set.
// A side = MCP step commands; B side = DSL. Both compared at canonical IR.
// Unwrap runs UE 5.0's xatlas LSCM unwrap (conformal charts packed into
// [0,1]^2); icosphere is the plugin's exact Sculta construction. A hard
// capability failure still surfaces as a FAIL from the framework.
public sealed class Modeling_UVNormals : ITestCase
{
    public string Name => "Modeling UV & Normals (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 205;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Unwrap(ctx);
        BuildQ2_Tangents(ctx);
        BuildQ3_SmoothFlat(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Unwrap(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_UV_Unwrap_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Box", new { size = new double[] { 100, 100, 100 }, name = "Box" });
        AddModelingStep(ctx, a, "unwrap", null, new { angle = 45, margin = 0.01, on = "Box" });
        const string b = "/Game/Tests/UE5_0/HS_UV_Unwrap_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_UV_Unwrap_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_Tangents(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_UV_Tan_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "cylinder", "Column", new { radius = 30, height = 100, segments = 24, name = "Column" });
        AddModelingStep(ctx, a, "unwrap", null, new { angle = 45, on = "Column" });
        // Part-scoped smoothing group: side faces (15 deg apart at 24 segments)
        // merge, caps (90 deg) stay hard. Explicit declaration, not implicit.
        AddModelingStep(ctx, a, "smooth", null, new { angle = 35, weighted = true, on = "Column" });
        AddModelingStep(ctx, a, "tangents", null, new { mode = "radial", origin = new double[] { 0, 0, 0 }, axis = "Z", on = "Column" });
        const string b = "/Game/Tests/UE5_0/HS_UV_Tan_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_UV_Tan_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_SmoothFlat(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_UV_Smooth_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "icosphere", "Ball", new { radius = 20, subdiv = 2, name = "Ball" });
        AddModelingStep(ctx, a, "smooth", null, new { angle = 35, weighted = true, on = "Ball" });
        AddModelingStep(ctx, a, "box", "Crate", new { size = new double[] { 40, 40, 40 }, name = "Crate" });
        AddModelingStep(ctx, a, "flat", null, new { on = "Crate" });
        const string b = "/Game/Tests/UE5_0/HS_UV_Smooth_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_UV_Smooth_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
