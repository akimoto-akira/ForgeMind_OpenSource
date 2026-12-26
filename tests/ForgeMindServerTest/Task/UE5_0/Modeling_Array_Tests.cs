// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface array (UE 5.0). Array(Count, Step, On) is linear and
// Radial(Count, Radius, Axis, On) is circular - two 1:1 Sculta op sets. Both
// merge copies into the On part. A side = MCP steps, B side = DSL, compared
// at canonical IR. Cut(Target:, On:) is copied as written.
public sealed class Modeling_Array : ITestCase
{
    public string Name => "Modeling Array (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 217;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_LinearArray(ctx);
        BuildQ2_RadialArray(ctx);
        BuildQ3_ArrayThenBoolean(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_LinearArray(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Arr_Linear_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "cylinder", "Rail1", new { radius = 2, height = 30, segments = 8, name = "Rail1", location = new double[] { -90, 0, 55 } });
        AddModelingStep(ctx, a, "array", null, new { count = 3, step = new double[] { 30, 0, 0 }, on = "Rail1" });
        // Step is the translation vector (Sculta array(n, step)). Count
        // semantics (N copies including the prototype or N extra copies)
        // follow one executor version; the part count is visually reviewed.
        const string b = "/Game/Tests/UE5_0/HS_Arr_Linear_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Arr_Linear_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_RadialArray(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Arr_Radial_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Slat", new { size = new double[] { 10, 10, 40 }, name = "Slat", location = new double[] { 0, -60, 20 } });
        AddModelingStep(ctx, a, "radial", null, new { count = 6, radius = 60, axis = "z", on = "Slat" });
        // Radial is an independent op: it cannot be interchanged with Array
        // in IR. Radius is the distance from the rotation axis (Sculta
        // radial(n, r=, axis=z)); every count/radius/axis param is explicit.
        const string b = "/Game/Tests/UE5_0/HS_Arr_Radial_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Arr_Radial_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_ArrayThenBoolean(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Arr_Order_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Rail", new { size = new double[] { 200, 10, 40 }, name = "Rail", location = new double[] { 0, -80, 20 } });
        AddModelingStep(ctx, a, "array", null, new { count = 4, step = new double[] { 50, 0, 0 }, on = "Rail" });
        AddModelingStep(ctx, a, "box", "_Notch", new { size = new double[] { 400, 10, 10 }, name = "_Notch", location = new double[] { 0, -80, 45 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Notch", on = "Rail" });
        AddModelingStep(ctx, a, "group", null, new { path = "fence", name = new[] { "Rail" } });
        // After Array merges its copies into Rail, later Cut and Group steps
        // still reference the original part name; no executor-private names
        // such as Rail_2 are introduced. The five-step order participates in
        // the A/B comparison.
        const string b = "/Game/Tests/UE5_0/HS_Arr_Order_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Arr_Order_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
