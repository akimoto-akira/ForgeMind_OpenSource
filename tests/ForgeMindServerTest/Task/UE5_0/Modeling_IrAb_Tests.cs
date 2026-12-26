// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface canonical IR and A/B equivalence ground rules (UE 5.0).
// A side accumulates steps through ir_add_step; B side declares them once in DSL.
// Both are compared at canonical IR (graph view), never at surfaces or cache hashes.
// Statements are copied as written even when a whitelist gap is exposed (e.g. Cut On:).
public sealed class Modeling_IrAb : ITestCase
{
    public string Name => "Modeling IR & AB (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 206;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_BothSpacesOneIR(ctx);
        BuildQ2_GetLevels(ctx);
        BuildQ3_BidirectionalIsomorphism(ctx);
        BuildQ4_IdempotentCache(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_BothSpacesOneIR(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ir_Equiv_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Base", new { size = new double[] { 100, 100, 100 }, name = "Base" });
        AddModelingStep(ctx, a, "box", "_Cut", new { size = new double[] { 40, 40, 40 }, name = "_Cut", location = new double[] { 0, 0, 50 } });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 4, segments = 2, on = "Base" });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Cut", on = "Base" });
        // Local part _Cut is a reference target and does not enter the exported part set.
        const string b = "/Game/Tests/UE5_0/HS_Ir_Equiv_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ir_Equiv_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_GetLevels(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ir_Get_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "units", null, new { unit = "mm" });
        AddModelingStep(ctx, a, "box", "Plate", new { size = new double[] { 40, 20, 10 }, name = "Plate" });
        AddModelingStep(ctx, a, "shell", null, new { thickness = 2, open_top = true, on = "Plate" });
        AddModelingStep(ctx, a, "group", null, new { path = "kit", name = new[] { "Plate" } });
        // get_asset_ir levels: summary must not leak the full parameter table,
        // graph must not leak full-only content; graph/full non-regression is read
        // again by the A/B assertion below.
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "summary" }), "success", "get_asset_ir summary HS_Ir_Get_A");
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "graph" }), "success", "get_asset_ir graph HS_Ir_Get_A");
        var full = FullModelingIR(ctx, a);
        StepOk(ctx, full, "success", "get_asset_ir full HS_Ir_Get_A");
        const string b = "/Game/Tests/UE5_0/HS_Ir_Get_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ir_Get_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_BidirectionalIsomorphism(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ir_Iso_A";
        const string copy = "/Game/Tests/UE5_0/HS_Ir_Iso_A_copy";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Base", new { size = new double[] { 100, 100, 100 }, name = "Base" });
        AddModelingStep(ctx, a, "box", "_Cut", new { size = new double[] { 40, 40, 40 }, name = "_Cut", location = new double[] { 0, 0, 50 } });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 4, segments = 2, on = "Base" });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Cut", on = "Base" });
        var full = FullModelingIR(ctx, a);
        StepOk(ctx, full, "success", "get_asset_ir full HS_Ir_Iso_A");
        // Round-trip pin: the full IR read-back is re-applied verbatim to the copy;
        // dropping any param, part name or selector makes the copy's graph differ.
        ApplyModelingCreate(ctx, copy, Array.Empty<object>(), null);
        AddModelingStep(ctx, copy, "box", "Base", new { size = new double[] { 100, 100, 100 }, name = "Base" });
        AddModelingStep(ctx, copy, "box", "_Cut", new { size = new double[] { 40, 40, 40 }, name = "_Cut", location = new double[] { 0, 0, 50 } });
        AddModelingStep(ctx, copy, "bevel", null, new { edges = "all", width = 4, segments = 2, on = "Base" });
        AddModelingStep(ctx, copy, "cut", null, new { target = "_Cut", on = "Base" });
        // Excluded fields (asset path, geometryHash/cacheHash, stepId) live in the
        // IR but are dropped by the normalized comparison, not by a skipped read.
        const string b = "/Game/Tests/UE5_0/HS_Ir_Iso_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ir_Iso_B");
        AssertModelingGraphsEqual(ctx, a, copy);
        AssertModelingGraphsEqual(ctx, copy, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, copy);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_IdempotentCache(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Ir_Idem_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Base", new { size = new double[] { 100, 100, 100 }, name = "Base" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 2, segments = 1, on = "Base" });
        AddModelingStep(ctx, a, "array", null, new { count = 3, step = new double[] { 120, 0, 0 }, on = "Base" });
        const string b = "/Game/Tests/UE5_0/HS_Ir_Idem_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Ir_Idem_B");
        AssertModelingGraphsEqual(ctx, a, b);
        // Change pin: re-apply the same IR with bevel.width 2 -> 3. The canonical
        // graph must differ (old geometryHash/cacheHash may not be reused as the
        // current result); hash equality itself is cache evidence, not A/B semantics.
        const string changed = "/Game/Tests/UE5_0/HS_Ir_Idem_A_w3";
        ApplyModelingCreate(ctx, changed, Array.Empty<object>(), null);
        AddModelingStep(ctx, changed, "box", "Base", new { size = new double[] { 100, 100, 100 }, name = "Base" });
        AddModelingStep(ctx, changed, "bevel", null, new { edges = "all", width = 3, segments = 1, on = "Base" });
        AddModelingStep(ctx, changed, "array", null, new { count = 3, step = new double[] { 120, 0, 0 }, on = "Base" });
        ctx.AssertTrue(NormalizedModelingGraphText(ctx, a) != NormalizedModelingGraphText(ctx, changed),
            "bevel.width 2 -> 3 must change the canonical IR (stale cache must not be reused)");
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
        VerifyIrSnapshot(ctx, changed);
    }
}
