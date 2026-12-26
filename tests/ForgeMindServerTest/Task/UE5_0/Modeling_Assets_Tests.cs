// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface modeling asset declaration and CRUD (UE 5.0).
// Static_mesh assets carry one [Pipeline] void Build() over a bounded Sculta
// instruction set; asset-level Collision / Source fields live in settings.
// All questions here are positive-path constructions; A side applies the IR
// step by step, B side declares the same statements in DSL, and both are
// compared at canonical IR (graph view). IR snapshots are taken for every
// asset to detect unintended drift.
public sealed class Modeling_Assets : ITestCase
{
    public string Name => "Modeling Assets (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 227;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_MinimalDeclaration(ctx);
        BuildQ2_CollisionAndUnits(ctx);
        BuildQ3_IncrementalSource(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_MinimalDeclaration(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Decl_Min_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["collision"] = "box" },
        });
        AddModelingStep(ctx, a, "box", "Base", new { size = new double[] { 100, 100, 100 }, name = "Base" });
        // The single pipeline step produces a named part, and Collision = box
        // is the only setting (explicit on both sides so the canonical IR
        // settings match). Undeclared Material / Source are explicitly absent
        // rather than appearing with implicit semantics. PascalCase Box lowers
        // to snake_case box in IR.
        const string b = "/Game/Tests/UE5_0/HS_Decl_Min_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Decl_Min_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_CollisionAndUnits(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Decl_Col_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["collision"] = "convex" },
        });
        AddModelingStep(ctx, a, "units", null, new { unit = "mm" });
        AddModelingStep(ctx, a, "box", "Plate", new { size = new double[] { 40, 20, 10 }, name = "Plate" });
        // Collision has a three-value domain (box default / convex / none);
        // Units is a pipeline statement (Sculta convention), defaults to
        // meters, and travels with the snapshot and export metadata. Both
        // settings and the statement order are carried by the IR comparison.
        const string b = "/Game/Tests/UE5_0/HS_Decl_Col_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Decl_Col_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_IncrementalSource(TestContext ctx)
    {
        // Build the original asset first, exactly as in Q1. Its snapshot and
        // mesh must stay unmodified by the incremental step below: the default
        // behavior is to generate a new _Mod asset, never overwrite the source.
        const string original = "/Game/Tests/UE5_0/HS_Decl_Src_A";
        ApplyModelingCreate(ctx, original, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["collision"] = "box" },
        });
        AddModelingStep(ctx, original, "box", "Base", new { size = new double[] { 100, 100, 100 }, name = "Base" });

        const string a = "/Game/Tests/UE5_0/HS_Decl_Src_A_Mod";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["source"] = "/Game/Tests/UE5_0/HS_Decl_Src_A" },
        });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "sharp", width = 2, segments = 1, on = "Base" });
        // Source is a snapshot reference ("based on X do Y"), not a full
        // construction description. The same source mesh with the same
        // operation sequence yields the same cached result. Pipeline-level
        // Load is a different mechanism (covered by mesh processing).
        const string b = "/Game/Tests/UE5_0/HS_Decl_Src_B_Mod";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Decl_Src_B_Mod");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, original);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
