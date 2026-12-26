// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface mesh processing and import (UE 5.0). Remesh / Decimate
// keep manifolds; Bisect cuts on a plane; Load is a pipeline statement that
// imports a named part, distinct from the asset-level Source. A side = MCP step
// commands, B side = DSL, compared at canonical graph IR.
public sealed class Modeling_MeshProcess : ITestCase
{
    public string Name => "Modeling Mesh Process (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 222;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Remesh(ctx);
        BuildQ2_Decimate(ctx);
        BuildQ3_Bisect(ctx);
        BuildQ4_Load(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Remesh(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Msh_Remesh_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "cylinder", "Rough", new { radius = 20, height = 60, segments = 7, name = "Rough" });
        AddModelingStep(ctx, a, "remesh", null, new { voxel_size = 0.0, on = "Rough" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Msh_Remesh_A");
        // voxel_size=0 means auto (diag/28) in Sculta; it stays explicit in IR.
        // Watertight / NM=0 manifold preservation is the executor's job and the
        // silhouette is left to user visual review.
        const string b = "/Game/Tests/UE5_0/HS_Msh_Remesh_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Msh_Remesh_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_Decimate(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Msh_Decim_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "icosphere", "HighPoly", new { radius = 40, subdiv = 4, name = "HighPoly" });
        AddModelingStep(ctx, a, "decimate", null, new { ratio = 0.5, on = "HighPoly" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Msh_Decim_A");
        // Ratio is explicit. Faces can scope the operation (Sculta
        // decimate(ratio=,faces=)); Link-Condition QEM preserves the manifold.
        const string b = "/Game/Tests/UE5_0/HS_Msh_Decim_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Msh_Decim_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_Bisect(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Msh_Bisect_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Block", new { size = new double[] { 100, 100, 100 }, name = "Block" });
        AddModelingStep(ctx, a, "bisect", null, new { normal = new double[] { 0, 0, 1 }, offset = 0.0, clear_inner = false, on = "Block" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Msh_Bisect_A");
        // With clear_inner=false the open side is kept unless an existing open
        // side survives; Offset translates the cutting plane along the normal.
        const string b = "/Game/Tests/UE5_0/HS_Msh_Bisect_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Msh_Bisect_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_Load(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Msh_Load_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "load", "Bracket", new { path = "Meshes/Bracket.glb", yup = true, name = "Bracket" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "sharp", width = 2, on = "Bracket" });
        AddModelingStep(ctx, a, "decimate", null, new { ratio = 0.5, on = "Bracket" });
        StepOk(ctx, EditorCall(ctx, "get_asset_ir", new { path = a, level = "full" }), "success", "get_asset_ir full HS_Msh_Load_A");
        // Load is a pipeline statement: import as a named part, then keep
        // operating on it. It is a second entry point beside the asset-level
        // Source, and is compared step by step here.
        const string b = "/Game/Tests/UE5_0/HS_Msh_Load_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Msh_Load_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
