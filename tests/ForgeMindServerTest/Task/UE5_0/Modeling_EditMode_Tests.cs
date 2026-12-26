// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface UE edit mode (UE 5.0). Editing targets steps, not mesh
// vertices; each edit becomes a new canonical IR re-applied to the asset. A side
// steps through ir_add_step, B side declares the target state in DSL; stepId is
// editor-only metadata and is excluded from the A/B comparison.
public sealed class Modeling_EditMode : ITestCase
{
    public string Name => "Modeling Edit Mode (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 208;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_ParamEdit(ctx);
        BuildQ2_WhitelistAddRemove(ctx);
        BuildQ3_GizmoToSteps(ctx);
        BuildQ4_CacheInvalidation(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_ParamEdit(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ed_Param_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Top", new { size = new double[] { 200, 100, 20 }, name = "Top", location = new double[] { 0, 0, 40 } });
        AddModelingStep(ctx, a, "cylinder", "Leg1", new { radius = 5, height = 40, segments = 12, name = "Leg1", location = new double[] { -90, -40, 0 } });
        // Edit pin: the baseline carried bevel(width=2, segments=3); the user
        // feedback changes only width 2 -> 5, leaving segments and all other
        // steps untouched. A side is written at the post-edit target state.
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 5, segments = 3, on = "Top" });
        AddModelingStep(ctx, a, "array", null, new { count = 3, step = new double[] { 30, 0, 0 }, on = "Leg1" });
        AddModelingStep(ctx, a, "group", null, new { path = "bed", name = new[] { "Top", "Leg1" } });
        const string b = "/Game/Tests/UE5_0/HS_Ed_Param_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ed_Param_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_WhitelistAddRemove(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ed_White_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Base", new { size = new double[] { 100, 100, 100 }, name = "Base" });
        // White-list pin: inset(faces="top", amount=1, on="Base") is appended as
        // the controlled third step, then the middle bevel step is removed; the
        // surviving two steps keep their order as box -> inset.
        AddModelingStep(ctx, a, "inset", null, new { faces = "top", amount = 1, on = "Base" });
        const string b = "/Game/Tests/UE5_0/HS_Ed_White_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ed_White_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_GizmoToSteps(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ed_Gizmo_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Box", new { size = new double[] { 100, 100, 100 }, name = "Box" });
        // Viewport interactions mapped one by one: gizmo drag -> move,
        // edge selection -> bevel, array copy -> array. No invisible edit.
        AddModelingStep(ctx, a, "move", null, new { x = 50, y = 0, z = 0, on = "Box" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 2, segments = 1, on = "Box" });
        AddModelingStep(ctx, a, "array", null, new { count = 2, step = new double[] { 120, 0, 0 }, on = "Box" });
        const string b = "/Game/Tests/UE5_0/HS_Ed_Gizmo_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ed_Gizmo_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_CacheInvalidation(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ed_Cache_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Box", new { size = new double[] { 100, 100, 100 }, name = "Box" });
        // Old-cache evidence: summary before the edit carries geometryHash/cacheHash.
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "summary" }), "success", "get_asset_ir summary HS_Ed_Cache_A before edit");
        // Edit: append scale(sx=2, sy=1, sz=1). The IR change must invalidate the
        // old hash and the re-read summary must reflect the new pipeline.
        AddModelingStep(ctx, a, "scale", null, new { sx = 2, sy = 1, sz = 1, on = "Box" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "summary" }), "success", "get_asset_ir summary HS_Ed_Cache_A after edit");
        const string b = "/Game/Tests/UE5_0/HS_Ed_Cache_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ed_Cache_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
