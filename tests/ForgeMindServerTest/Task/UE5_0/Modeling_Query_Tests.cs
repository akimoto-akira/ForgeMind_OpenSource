// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface modeling queries (UE 5.0). Clearance / Section /
// Features mirror Sculta 1:1. Query statements themselves are pipeline steps
// and take part in the canonical IR comparison; query results are observation
// data rather than IR fields, so their determinism is noted per question.
// IR snapshots are taken for every A/B asset to detect unintended drift.
public sealed class Modeling_Query : ITestCase
{
    public string Name => "Modeling Query (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 225;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Clearance(ctx);
        BuildQ2_Section(ctx);
        BuildQ3_Features(ctx);
        BuildQ4_QueryCombo(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Clearance(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Qry_Clear_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Base", new { size = new double[] { 100, 60, 8 }, name = "Base" });
        AddModelingStep(ctx, a, "box", "Peg", new { size = new double[] { 20, 20, 40 }, name = "Peg", location = new double[] { 0, 0, 40 } });
        AddModelingStep(ctx, a, "clearance", null, new { a = "Base", b = "Peg" });
        // The query has no geometry side effect but is still recorded in IR.
        // The gap value is deterministic observation data (BVH-accelerated 3D
        // gap query); replaying the same IR yields the same value. Cross-check
        // against the assembled fit is a user visual review, not an IR field.
        const string b = "/Game/Tests/UE5_0/HS_Qry_Clear_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Qry_Clear_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_Section(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Qry_Sect_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "cylinder", "Col", new { radius = 30, height = 100, segments = 32, name = "Col" });
        AddModelingStep(ctx, a, "section", null, new { part = "Col", z = 50.0 });
        // Section of this cylinder is one loop with area ~= pi * 30^2, and the
        // result is stable on replay. A z outside the part height is reported
        // honestly as an empty loop / zero area, not as an error.
        const string b = "/Game/Tests/UE5_0/HS_Qry_Sect_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Qry_Sect_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_Features(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Qry_Feat_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Plate", new { size = new double[] { 100, 60, 8 }, name = "Plate" });
        AddModelingStep(ctx, a, "cylinder", "Boss", new { radius = 12, height = 20, segments = 16, name = "Boss", location = new double[] { 0, 0, 14 } });
        AddModelingStep(ctx, a, "add", null, new { target = "Boss", on = "Plate" });
        AddModelingStep(ctx, a, "cylinder", "_Bore", new { radius = 6, height = 40, segments = 16, name = "_Bore", location = new double[] { 0, 0, 14 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Bore", on = "Plate" });
        AddModelingStep(ctx, a, "features", null, new { part = "Plate" });
        // Facts (planes, holes/bosses, symmetry, wall thickness min/p01/med)
        // are deterministic for identical geometry and are also reachable via
        // inspect(part=...). A failed extraction must be reported, never a
        // silently empty fact table.
        const string b = "/Game/Tests/UE5_0/HS_Qry_Feat_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Qry_Feat_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_QueryCombo(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Qry_Bad_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Base", new { size = new double[] { 100, 60, 8 }, name = "Base" });
        AddModelingStep(ctx, a, "box", "Peg", new { size = new double[] { 20, 20, 40 }, name = "Peg", location = new double[] { 0, 0, 40 } });
        AddModelingStep(ctx, a, "clearance", null, new { a = "Base", b = "Peg" });
        AddModelingStep(ctx, a, "section", null, new { part = "Base", z = 4.0 });
        AddModelingStep(ctx, a, "features", null, new { part = "Base" });
        // All three queries coexist with geometry in declaration order; the
        // ordering between queries and geometry is semantic and is preserved
        // step by step. Sculta lint / --critique is only a design reference;
        // ForgeMind checks the canonical IR read-back and observation output.
        const string b = "/Game/Tests/UE5_0/HS_Qry_Bad_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Qry_Bad_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
