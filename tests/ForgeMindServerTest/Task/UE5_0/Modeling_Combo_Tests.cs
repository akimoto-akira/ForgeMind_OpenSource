// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface combined pipelines (UE 5.0). The assertions are on
// canonical IR step sequences and part sets, not on geometry appearance.
// Multi-statement pipelines run in declaration order with no implicit
// re-ordering; every asset is a static_mesh with per-part collision.
// IR snapshots are taken for every A/B asset to detect unintended drift.
// Mesh silhouettes and material slot visuals are left to user visual review.
public sealed class Modeling_Combo : ITestCase
{
    public string Name => "Modeling Combo (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 224;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Bed(ctx);
        BuildQ2_Doorway(ctx);
        BuildQ3_Batch(ctx);
        BuildQ4_Column(ctx);
        BuildQ5_MappingBoundary(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Bed(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Combo_Bed_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Top", new { size = new double[] { 200, 100, 12 }, name = "Top", location = new double[] { 0, 0, 32 } });
        AddModelingStep(ctx, a, "cylinder", "Leg1", new { radius = 5, height = 26, segments = 12, name = "Leg1", location = new double[] { -90, -40, 13 } });
        AddModelingStep(ctx, a, "array", null, new { count = 2, step = new double[] { 180, 0, 0 }, on = "Leg1" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Leg1" });
        AddModelingStep(ctx, a, "box", "Mattress", new { size = new double[] { 192, 94, 16 }, name = "Mattress", location = new double[] { 4, 0, 46 } });
        AddModelingStep(ctx, a, "box", "Headboard", new { size = new double[] { 8, 100, 60 }, name = "Headboard", location = new double[] { -96, 0, 68 } });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 2, segments = 3, on = "Mattress" });
        AddModelingStep(ctx, a, "group", null, new { path = "bed", name = new[] { "Top", "Leg1", "Mattress", "Headboard" } });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "graph" }), "success", "get_asset_ir graph HS_Combo_Bed_A");
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "summary" }), "success", "get_asset_ir summary HS_Combo_Bed_A");
        // Eight steps in declaration order: bed frame slab, four legs at the
        // frame corners (array + mirror), an inset mattress sitting on the
        // frame, a headboard on the short X-end (not a long-side backrest),
        // bevel on the mattress and group. The part set holds Top / Leg1 /
        // Mattress / Headboard; the group carries the complete member array.
        // Radial / Array operators themselves are covered by 217 Modeling Array.
        const string b = "/Game/Tests/UE5_0/HS_Combo_Bed_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Combo_Bed_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_Doorway(TestContext ctx)
    {
        // One [Modeling] block is one asset and one pipeline. The doorway cut
        // belongs only to the wall asset; _DoorCut is never visible in the
        // leaf pipeline. The arc_tube frame is a separate asset on both sides,
        // paired as the third A/B block.
        const string wallA = "/Game/Tests/UE5_0/HS_Combo_Doorway_A";
        ApplyModelingCreate(ctx, wallA, Array.Empty<object>(), null);
        AddModelingStep(ctx, wallA, "box", "Wall", new { size = new double[] { 1000, 20, 250 }, name = "Wall" });
        AddModelingStep(ctx, wallA, "box", "_DoorCut", new { size = new double[] { 100, 40, 210 }, name = "_DoorCut", location = new double[] { 0, 0, 105 } });
        AddModelingStep(ctx, wallA, "cut", null, new { target = "_DoorCut", on = "Wall" });

        const string leafA = "/Game/Tests/UE5_0/HS_Combo_DoorLeaf_A";
        ApplyModelingCreate(ctx, leafA, Array.Empty<object>(), null);
        AddModelingStep(ctx, leafA, "box", "Leaf", new { size = new double[] { 90, 6, 200 }, name = "Leaf" });
        AddModelingStep(ctx, leafA, "inset", null, new { faces = "sides", amount = 1.5, on = "Leaf" });

        const string frameA = "/Game/Tests/UE5_0/HS_Combo_Frame_A";
        ApplyModelingCreate(ctx, frameA, Array.Empty<object>(), null);
        AddModelingStep(ctx, frameA, "arc_tube", "Frame", new
        {
            center = new double[] { 0, 0, 105 },
            rx = 50,
            rz = 105,
            start = -90,
            end = 90,
            radius = 4,
            name = "Frame",
        });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = wallA, level = "graph" }), "success", "get_asset_ir graph HS_Combo_Doorway_A");
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = leafA, level = "graph" }), "success", "get_asset_ir graph HS_Combo_DoorLeaf_A");
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = frameA, level = "graph" }), "success", "get_asset_ir graph HS_Combo_Frame_A");

        const string wallB = "/Game/Tests/UE5_0/HS_Combo_Doorway_B";
        const string leafB = "/Game/Tests/UE5_0/HS_Combo_DoorLeaf_B";
        const string frameB = "/Game/Tests/UE5_0/HS_Combo_Frame_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = wallB }), "saved", "save_asset HS_Combo_Doorway_B");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = leafB }), "saved", "save_asset HS_Combo_DoorLeaf_B");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = frameB }), "saved", "save_asset HS_Combo_Frame_B");
        AssertModelingGraphsEqual(ctx, wallA, wallB);
        AssertModelingGraphsEqual(ctx, leafA, leafB);
        AssertModelingGraphsEqual(ctx, frameA, frameB);
        VerifyIrSnapshot(ctx, wallA);
        VerifyIrSnapshot(ctx, leafA);
        VerifyIrSnapshot(ctx, frameA);
        VerifyIrSnapshot(ctx, wallB);
        VerifyIrSnapshot(ctx, leafB);
        VerifyIrSnapshot(ctx, frameB);
    }

    private static void BuildQ3_Batch(TestContext ctx)
    {
        // Every asset in this domain is a static_mesh: the floor and wall are
        // built as separate paired blocks, and the combined block carries both
        // as independent parts gathered by Group (no boolean union, so each
        // part keeps its own tight box collider instead of one L-shaped hull).
        const string floorA = "/Game/Tests/UE5_0/HS_Combo_Floor_A";
        ApplyModelingCreate(ctx, floorA, Array.Empty<object>(), null);
        AddModelingStep(ctx, floorA, "box", "Floor", new { size = new double[] { 1000, 800, 10 }, name = "Floor" });
        AddModelingStep(ctx, floorA, "shell", null, new { thickness = 10, open_top = true, on = "Floor" });

        const string wallA = "/Game/Tests/UE5_0/HS_Combo_Wall_A";
        ApplyModelingCreate(ctx, wallA, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["collision"] = "box" },
        });
        AddModelingStep(ctx, wallA, "box", "Wall", new { size = new double[] { 1000, 20, 250 }, name = "Wall" });

        const string a = "/Game/Tests/UE5_0/HS_Combo_Batch_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["collision"] = "box" },
        });
        AddModelingStep(ctx, a, "box", "Floor", new { size = new double[] { 1000, 800, 10 }, name = "Floor" });
        AddModelingStep(ctx, a, "box", "Wall", new { size = new double[] { 1000, 20, 250 }, name = "Wall", location = new double[] { 0, -400, 125 } });
        AddModelingStep(ctx, a, "group", null, new { path = "Room", name = new[] { "Floor", "Wall" } });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "graph" }), "success", "get_asset_ir graph HS_Combo_Batch_A");

        const string floorB = "/Game/Tests/UE5_0/HS_Combo_Floor_B";
        const string wallB = "/Game/Tests/UE5_0/HS_Combo_Wall_B";
        const string b = "/Game/Tests/UE5_0/HS_Combo_Batch_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = floorB }), "saved", "save_asset HS_Combo_Floor_B");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = wallB }), "saved", "save_asset HS_Combo_Wall_B");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Combo_Batch_B");
        AssertModelingIRsEqual(ctx, floorA, floorB);
        AssertModelingIRsEqual(ctx, wallA, wallB);
        AssertModelingIRsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, floorA);
        VerifyIrSnapshot(ctx, wallA);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, floorB);
        VerifyIrSnapshot(ctx, wallB);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_Column(TestContext ctx)
    {
        // M_Stone / M_Gold are shared prerequisites; create them idempotently
        // so this case also works when run alone.
        EnsureMaterial(ctx, "/Game/Materials/M_Stone");
        EnsureMaterial(ctx, "/Game/Materials/M_Gold");
        const string a = "/Game/Tests/UE5_0/HS_Combo_Column_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?>
            {
                ["material"] = "/Game/Materials/M_Stone",
                ["material_override"] = new Dictionary<string, object?> { ["1"] = "/Game/Materials/M_Gold" },
            },
        });
        AddModelingStep(ctx, a, "cylinder", "Column", new { radius = 40, height = 300, segments = 16, name = "Column" });
        AddModelingStep(ctx, a, "inset", null, new { faces = "sides", amount = 2, on = "Column" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 1, segments = 2, on = "Column" });
        AddModelingStep(ctx, a, "unwrap", null, new { angle = 45, on = "Column" });
        AddModelingStep(ctx, a, "mat", null, new { name = "stone", color = new double[] { 0.6, 0.58, 0.55 }, roughness = 0.7, on = "Column" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Combo_Column_A");
        // Five pipeline statements (geometry / UV / material declaration) plus
        // settings slot bindings. Layer separation is asserted by the full IR
        // comparison below; SetMaterial and UV visuals are user-reviewed.
        const string b = "/Game/Tests/UE5_0/HS_Combo_Column_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Combo_Column_B");
        AssertModelingIRsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ5_MappingBoundary(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Combo_Bound_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["collision"] = "none" },
        });
        AddModelingStep(ctx, a, "sheet", "Ground", new
        {
            grid = new[]
            {
                new[]
                {
                    new double[] { -1000, -1000, 0 }, new double[] { 1000, -1000, 0 },
                    new double[] { 1000, 1000, 0 }, new double[] { -1000, 1000, 0 },
                },
            },
            t = 10,
            closed = true,
            name = "Ground",
        });
        var full = FullModelingIR(ctx, a);
        StepOk(ctx, full, "success", "get_asset_ir full HS_Combo_Bound_A");
        // The legal decomposition of the "beach pebble area" is Sheet (or box
        // + shell) with collision=none. The positive-path IR must carry no
        // image payload and no natural-language prompt: outline -> primitive
        // size / Move, holes -> Cut / Inset, rounds -> Bevel / Subsurf, while
        // pixel-guessed coordinates / finished-name-as-part / occlusion-as-fact /
        // pixel-copy-as-material are disallowed and never appear here.
        string fullText = full.ToJsonString();
        ctx.AssertTrue(!fullText.Contains("image", StringComparison.OrdinalIgnoreCase)
            && !fullText.Contains("prompt", StringComparison.OrdinalIgnoreCase)
            && !fullText.Contains("natural", StringComparison.OrdinalIgnoreCase),
            "mapping boundary: positive-path IR must carry no image or natural-language field");

        const string b = "/Game/Tests/UE5_0/HS_Combo_Bound_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Combo_Bound_B");
        AssertModelingIRsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
