// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface level_placement (UE 5.0). The mesh under placement is
// one whole asset: modeling instructions only shape the face structure, and
// every face stores the material slot index its instruction declared (m) -
// the face->slot mapping is part of the canonical IR and is queryable (the
// expected mapping is precomputed in the pin below). A side builds the merged
// mesh via MCP steps, B side declares it in DSL, both compared at canonical IR.
public sealed class Modeling_Placement : ITestCase
{
    public string Name => "Modeling Level Placement (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 207;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_MergedMesh(ctx);
        BuildQ2_ModelingRotation(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_MergedMesh(TestContext ctx)
    {
        const string geoA = "/Game/Tests/UE5_0/HS_Place_Geo_A";
        ApplyModelingCreate(ctx, geoA, Array.Empty<object>(), null);
        AddModelingStep(ctx, geoA, "box", "Floor", new { size = new double[] { 600, 600, 20 }, m = 0, name = "Floor" });
        AddModelingStep(ctx, geoA, "box", "Wall_N", new { size = new double[] { 600, 20, 250 }, m = 1, name = "Wall_N", location = new double[] { 0, -400, 125 } });
        // Face-slot pin, precomputed from the construction order: a box is 12
        // triangles, Floor carries slot 0 (first 12) and Wall_N slot 1 (last
        // 12). The mapping is queryable via get_asset_ir face_slots.
        var full = FullModelingIR(ctx, geoA);
        StepOk(ctx, full, "success", "get_asset_ir full HS_Place_Geo_A");
        var slots = full["response"]?["definition"]?["face_slots"]?.AsArray();
        ctx.AssertTrue(slots != null && slots.Count == 24,
            "face_slots must hold 24 entries (2 boxes x 12 triangles)");
        bool slotsOk = slots != null;
        for (int i = 0; slotsOk && i < slots.Count; i++)
        {
            slotsOk = slots[i]!.GetValue<int>() == (i < 12 ? 0 : 1);
        }
        ctx.AssertTrue(slotsOk, "face->slot pin: Floor faces slot 0 (first 12), Wall_N slot 1 (last 12)");

        const string geoB = "/Game/Tests/UE5_0/HS_Place_Geo_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, geoA, geoB);
        VerifyIrSnapshot(ctx, geoA);
        VerifyIrSnapshot(ctx, geoB);
    }

    private static void BuildQ2_ModelingRotation(TestContext ctx)
    {
        // Rotation is a modeling step on the geometry (rot), not a placement
        // transform on an empty UDataAsset carrier.
        const string a = "/Game/Tests/UE5_0/HS_Place_Rot_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Wall", new { size = new double[] { 1000, 20, 250 }, name = "Wall" });
        AddModelingStep(ctx, a, "rot", null, new { rx = 0, ry = 0, rz = 90, on = "Wall" });

        const string b = "/Game/Tests/UE5_0/HS_Place_Rot_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Place_Rot_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
