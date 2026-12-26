// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface scene and instancing semantics (UE 5.0). Group,
// Inst, Pivot, DecalAnchor, Units and Del mirror Sculta 1:1. A pipeline yields
// a named part set; both spaces are compared at canonical IR, so statement
// order and every parameter are asserted here while visual results are left
// to user review. IR snapshots are taken for every A/B asset to detect
// unintended drift.
public sealed class Modeling_Scene : ITestCase
{
    public string Name => "Modeling Scene (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 226;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Group(ctx);
        BuildQ2_Inst(ctx);
        BuildQ3_Pivot(ctx);
        BuildQ4_DecalAndUnits(ctx);
        BuildQ5_Del(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Group(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Scn_Group_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Top", new { size = new double[] { 200, 100, 20 }, name = "Top", location = new double[] { 0, 0, 40 } });
        AddModelingStep(ctx, a, "cylinder", "Leg1", new { radius = 5, height = 40, segments = 12, name = "Leg1", location = new double[] { -90, -40, 0 } });
        AddModelingStep(ctx, a, "group", null, new { path = "bed", name = new[] { "Top", "Leg1" } });
        // Both Group("parent/child") and Group(path, [members]) are in the
        // Sculta semantics; the group hierarchy boundary includes all
        // descendants (bounding-box view). The member array is asserted via
        // the canonical IR comparison below.
        const string b = "/Game/Tests/UE5_0/HS_Scn_Group_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Scn_Group_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_Inst(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Scn_Inst_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "EdgeL", new { size = new double[] { 4, 4, 180 }, name = "EdgeL", location = new double[] { -40, 0, 0 } });
        AddModelingStep(ctx, a, "inst", "EdgeR", new { proto = "EdgeL", at = new double[] { 40, 0, 0 }, name = "EdgeR" });
        AddModelingStep(ctx, a, "group", null, new { path = "mirror", name = new[] { "EdgeL", "EdgeR" } });
        // Inst is a lightweight instance of the shared Arc prototype (Sculta
        // O(1) memory). Scale may be shared or per-instance; on export
        // identical meshes are de-duplicated into one shared mesh. Only the
        // declared instance form is built in this A/B pair.
        const string b = "/Game/Tests/UE5_0/HS_Scn_Inst_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Scn_Inst_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_Pivot(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Scn_Pivot_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Door", new { size = new double[] { 100, 20, 250 }, name = "Door", location = new double[] { 0, 0, 125 } });
        AddModelingStep(ctx, a, "pivot", null, new { mode = "base", on = "Door" });
        AddModelingStep(ctx, a, "pivot", null, new { point = new double[] { -50, 0, 0 }, on = "Door" });
        // All three Pivot forms (origin / base / center or an explicit point)
        // align with Sculta verbatim. Geometry is stored relative to the
        // pivot so the world position is unchanged (user visual review), and
        // declaration order keeps the set-last pivot statement explicit.
        const string b = "/Game/Tests/UE5_0/HS_Scn_Pivot_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Scn_Pivot_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_DecalAndUnits(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Scn_Decal_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "units", null, new { unit = "cm" });
        AddModelingStep(ctx, a, "box", "Crate", new { size = new double[] { 50, 20, 60 }, name = "Crate" });
        AddModelingStep(ctx, a, "decal_anchor", null, new
        {
            name = "label",
            size = new double[] { 20, 10, 1 },
            at = new double[] { 0, 10, 30 },
            normal = new double[] { 0, 1, 0 },
            up = new double[] { 0, 0, 1 },
            mode = "foil_sticker",
            on = "Crate",
        });
        // Units travels with the snapshot and is carried into export metadata
        // (step/3mf carry the unit, glb scales to meters). The DecalAnchor OBB
        // follows its part transform and enters glTF extras; the rendered
        // decal appearance is a user visual review, not an IR field.
        const string b = "/Game/Tests/UE5_0/HS_Scn_Decal_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Scn_Decal_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ5_Del(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Scn_Del_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Base", new { size = new double[] { 100, 100, 100 }, name = "Base" });
        AddModelingStep(ctx, a, "box", "_Jig", new { size = new double[] { 10, 10, 10 }, name = "_Jig", location = new double[] { 0, 0, 120 } });
        AddModelingStep(ctx, a, "del", null, new { name = "_Jig" });
        // Del aligns with Sculta del("name"): it removes a named part or  an
        // instance set. An underscore part already stays out of export; Del
        // explicitly removes it from the part set and frees the name for a
        // later declaration. The remaining part set is checked via the IR.
        const string b = "/Game/Tests/UE5_0/HS_Scn_Del_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Scn_Del_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
