// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

public sealed class Modeling_LargeProp : ITestCase
{
    public string Name => "Modeling Large Prop (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 228;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Gearbox(ctx);
        BuildQ2_ArrayStack(ctx);
        BuildQ3_LongPipe(ctx);
        BuildQ4_Stress(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Gearbox(TestContext ctx)
    {
        // 1 - Precision transmission assembly (full set of 16 primitives at high segmentation)
        const string a = "/Game/Tests/UE5_0/HS_Prop_Gearbox_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "BasePlate", new { size = new object[] { 200, 140, 30 }, @name = "BasePlate" });
        AddModelingStep(ctx, a, "cylinder", "MainShaft", new { radius = 45, height = 120, segments = 64, axis = "z", @name = "MainShaft", location = new object[] { 0, 0, 75 } });
        AddModelingStep(ctx, a, "cone", "ConeCap", new { r0 = 30, r1 = 12, height = 60, segments = 48, @name = "ConeCap", location = new object[] { 0, 0, 165 } });
        AddModelingStep(ctx, a, "sphere", "Bearing", new { radius = 25, segments = 48, rings = 24, @name = "Bearing", location = new object[] { 0, 0, 200 } });
        AddModelingStep(ctx, a, "icosphere", "Joint", new { radius = 18, subdiv = 3, @name = "Joint", location = new object[] { 70, 0, 60 } });
        AddModelingStep(ctx, a, "torus", "Gasket", new { radius = 40, tube = 6, segments = 64, rings = 24, @name = "Gasket", location = new object[] { 0, 0, 30 } });
        AddModelingStep(ctx, a, "pipe", "Sleeve", new { outer_radius = 28, inner_radius = 18, height = 90, @name = "Sleeve", location = new object[] { -70, 0, 75 } });
        AddModelingStep(ctx, a, "revolve", "Flange", new { profile = new object[] { new object[] { 10, 0 }, new object[] { 22, 10 }, new object[] { 22, 50 }, new object[] { 14, 60 } }, segments = 48, @name = "Flange", location = new object[] { 0, 60, 30 } });
        AddModelingStep(ctx, a, "extrude2d", "Bracket", new { outer = new object[] { new object[] { -20, -20 }, new object[] { 20, -20 }, new object[] { 20, 20 }, new object[] { -20, 20 } }, z0 = 0, z1 = 25, @name = "Bracket", location = new object[] { 60, 50, 30 } });
        AddModelingStep(ctx, a, "loft", "Neck", new { sections = new object[] { new object[] { 0, new object[] { new object[] { 8, 8 }, new object[] { -8, 8 }, new object[] { -8, -8 }, new object[] { 8, -8 } } }, new object[] { 40, new object[] { new object[] { 5, 5 }, new object[] { -5, 5 }, new object[] { -5, -5 }, new object[] { 5, -5 } } } }, t = 0, @name = "Neck", location = new object[] { -60, 50, 30 } });
        AddModelingStep(ctx, a, "sheet", "Cover", new { grid = new object[] { new object[] { new object[] { -30, -30, 0 }, new object[] { 30, -30, 0 }, new object[] { 30, 30, 0 }, new object[] { -30, 30, 0 } } }, t = 2, closed = true, @name = "Cover", location = new object[] { 0, -60, 120 } });
        AddModelingStep(ctx, a, "gear", "CrownGear", new { teeth = 48, module = 2, height = 16, bore = 12, @name = "CrownGear", location = new object[] { 0, 0, 145 } });
        AddModelingStep(ctx, a, "arc_tube", "HoseArc", new { center = new object[] { 0, 0, 90 }, rx = 80, rz = 80, start = -90, end = 90, radius = 5, @name = "HoseArc", location = new object[] { 0, -40, 0 } });
        AddModelingStep(ctx, a, "tube", "Conduit", new { path = new object[] { new object[] { 0, 0, 0 }, new object[] { 0, 0, 40 }, new object[] { 30, 0, 60 } }, radius = 4, @name = "Conduit", location = new object[] { 80, -40, 30 } });
        AddModelingStep(ctx, a, "thread", "Bolt", new { r0 = 10, r1 = 8, pitch = 2, turns = 12, @name = "Bolt", location = new object[] { -80, -50, 30 } });
        AddModelingStep(ctx, a, "text3d", "Stamp", new { text = "MK4", height = 14, depth = 3, @name = "Stamp", location = new object[] { 0, 72, 35 } });
        const string b = "/Game/Tests/UE5_0/HS_Prop_Gearbox_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_ArrayStack(TestContext ctx)
    {
        // 2 - Multi-level array and mirror stacking (part count and symmetry limits)
        const string a = "/Game/Tests/UE5_0/HS_Prop_ArrayStack_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "cylinder", "Pillar", new { radius = 6, height = 140, segments = 24, @name = "Pillar", location = new object[] { 0, -120, 70 } });
        AddModelingStep(ctx, a, "radial", null, new { count = 24, radius = 120, axis = "z", on = "Pillar" });
        AddModelingStep(ctx, a, "box", "Fin", new { size = new object[] { 20, 20, 20 }, @name = "Fin", location = new object[] { -110, 0, 160 } });
        AddModelingStep(ctx, a, "array", null, new { count = 12, step = new object[] { 20, 0, 0 }, on = "Fin" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "x", on = "Fin" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Fin" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "z", on = "Fin" });
        AddModelingStep(ctx, a, "move", null, new { x = 0, y = 0, z = -15, on = "Fin" });
        AddModelingStep(ctx, a, "rot", null, new { rx = 0, ry = 0, rz = 30, on = "Fin" });
        AddModelingStep(ctx, a, "scale", null, new { sx = 1.2, sy = 1.2, sz = 1.0, on = "Fin" });
        AddModelingStep(ctx, a, "cylinder", "Pin", new { radius = 4, height = 60, segments = 16, @name = "Pin", location = new object[] { 40, 0, 30 } });
        AddModelingStep(ctx, a, "radial", null, new { count = 18, radius = 40, axis = "z", on = "Pin" });
        const string b = "/Game/Tests/UE5_0/HS_Prop_ArrayStack_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_LongPipe(TestContext ctx)
    {
        // 3 - Full-operator long pipeline (30+ cross-category chained steps)
        const string a = "/Game/Tests/UE5_0/HS_Prop_LongPipe_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Chassis", new { size = new object[] { 160, 100, 40 }, @name = "Chassis", location = new object[] { 0, 0, 20 } });
        AddModelingStep(ctx, a, "extrude", null, new { faces = "top", depth = 30, on = "Chassis" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 3, segments = 3, on = "Chassis" });
        AddModelingStep(ctx, a, "inset", null, new { faces = "sides", amount = 2, depth = 1, on = "Chassis" });
        AddModelingStep(ctx, a, "shell", null, new { thickness = 4, open_top = true, on = "Chassis" });
        AddModelingStep(ctx, a, "subsurf", null, new { levels = 2, crease = true, on = "Chassis" });
        AddModelingStep(ctx, a, "cylinder", "Core", new { radius = 20, height = 120, segments = 32, @name = "Core", location = new object[] { 0, 0, 80 } });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "top_rim", width = 2, segments = 2, on = "Core" });
        AddModelingStep(ctx, a, "box", "Tool1", new { size = new object[] { 40, 40, 40 }, @name = "Tool1", location = new object[] { 0, 0, 160 } });
        AddModelingStep(ctx, a, "add", null, new { target = "Tool1", on = "Core" });
        AddModelingStep(ctx, a, "cylinder", "Tool2", new { radius = 8, height = 160, segments = 24, @name = "Tool2", location = new object[] { 30, 0, 80 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "Tool2", on = "Core" });
        AddModelingStep(ctx, a, "cylinder", "Tool3", new { radius = 8, height = 160, segments = 24, @name = "Tool3", location = new object[] { -30, 0, 80 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "Tool3", on = "Core" });
        AddModelingStep(ctx, a, "box", "Tool4", new { size = new object[] { 50, 10, 40 }, @name = "Tool4", location = new object[] { 0, 0, 150 } });
        AddModelingStep(ctx, a, "intersect", null, new { target = "Tool4", on = "Core" });
        AddModelingStep(ctx, a, "move", null, new { x = 10, y = 0, z = 0, on = "Core" });
        AddModelingStep(ctx, a, "rot", null, new { rx = 0, ry = 0, rz = 15, on = "Core" });
        AddModelingStep(ctx, a, "scale", null, new { sx = 1.05, sy = 1.05, sz = 1.0, on = "Core" });
        AddModelingStep(ctx, a, "align", null, new { axis = "z", mode = "min", value = 0, on = "Core" });
        AddModelingStep(ctx, a, "align", null, new { axis = "x", mode = "center", value = 0, on = "Core" });
        AddModelingStep(ctx, a, "bezier", "RibPath", new { @name = "RibPath", points = new object[] { new object[] { 0, 0, 0 }, new object[] { 40, 0, 30 }, new object[] { 80, 0, 60 } }, segs = 24 });
        AddModelingStep(ctx, a, "tube", "Rib", new { path = "RibPath", radius = 3, @name = "Rib", location = new object[] { 0, 0, 40 } });
        AddModelingStep(ctx, a, "sweep", "RibSweep", new { profile = new object[] { new object[] { 0, 0 }, new object[] { 6, 0 }, new object[] { 6, 6 }, new object[] { 0, 6 } }, path = "RibPath", scale_end = 0.5, twist = 15, closed = true, on = "Rib", @name = "RibSweep" });
        AddModelingStep(ctx, a, "unwrap", null, new { angle = 45, margin = 0.01, on = "Chassis" });
        AddModelingStep(ctx, a, "tangents", null, new { mode = "radial", origin = new object[] { 0, 0, 0 }, axis = "z", on = "Core" });
        AddModelingStep(ctx, a, "smooth", null, new { angle = 35, weighted = true, on = "Chassis" });
        AddModelingStep(ctx, a, "mat", "alloy", new { @name = "alloy", color = new object[] { 0.7, 0.72, 0.75 }, metallic = 0.8, roughness = 0.3, on = "Chassis" });
        AddModelingStep(ctx, a, "color", null, new { r = 0.2, g = 0.4, b = 0.8, a = 1, on = "Core" });
        AddModelingStep(ctx, a, "group", null, new { path = "assembly/main", @name = new object[] { "Chassis", "Core", "Rib" } });
        const string b = "/Game/Tests/UE5_0/HS_Prop_LongPipe_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_Stress(TestContext ctx)
    {
        // 4 - Extreme parameters and collision stress test (high subdivision, heavy topology, multiple material slots, three collision value domains)
        const string a0 = "/Game/Tests/UE5_0/HS_Prop_Stress_A";
        ApplyModelingCreate(ctx, a0, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["collision"] = "box" },
        });
        AddModelingStep(ctx, a0, "icosphere", "Shell", new { radius = 60, subdiv = 3, @name = "Shell", location = new object[] { 0, 0, 120 } });
        AddModelingStep(ctx, a0, "deform", null, new { type = "bend", axis = "x", angle = 60, factor = 0.5, subdivs = 2, on = "Shell" });
        AddModelingStep(ctx, a0, "remesh", null, new { voxel_size = 4, on = "Shell" });
        AddModelingStep(ctx, a0, "decimate", null, new { ratio = 0.35, on = "Shell" });
        AddModelingStep(ctx, a0, "bisect", null, new { normal = new object[] { 0, 0, 1 }, offset = 0, clear_inner = false, on = "Shell" });
        AddModelingStep(ctx, a0, "vcolor", null, new { color = new object[] { 0.1, 0.5, 0.9 }, low = new object[] { 0.2, 0.2, 0.2 }, high = new object[] { 0.9, 0.9, 0.9 }, axis = "z", sun = new object[] { 0.4, 0.7, 0.9 }, shadow = new object[] { 0.1, 0.1, 0.2 }, ambient = 0.35, steps = 8, ao = 1, faces = "all", multiply = false, on = "Shell" });
        AddModelingStep(ctx, a0, "mat", "shell_mat", new { @name = "shell_mat", color = new object[] { 0.3, 0.6, 0.9 }, metallic = 0.2, roughness = 0.4, alpha = 1, transmission = 0, double_sided = false, on = "Shell" });
        AddModelingStep(ctx, a0, "box", "Plinth", new { size = new object[] { 120, 120, 20 }, @name = "Plinth", location = new object[] { 0, 0, 10 }, m = 0 });
        AddModelingStep(ctx, a0, "box", "Cap", new { size = new object[] { 40, 40, 40 }, @name = "Cap", location = new object[] { 0, 0, 180 }, m = 1 });
        AddModelingStep(ctx, a0, "group", null, new { path = "stress/root", @name = new object[] { "Shell", "Plinth", "Cap" } });
        const string b0 = "/Game/Tests/UE5_0/HS_Prop_Stress_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, a0, b0);
        VerifyIrSnapshot(ctx, a0);
        VerifyIrSnapshot(ctx, b0);
        const string a1 = "/Game/Tests/UE5_0/HS_Prop_Stress_Convex_A";
        ApplyModelingCreate(ctx, a1, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["collision"] = "convex" },
        });
        AddModelingStep(ctx, a1, "icosphere", "Shell", new { radius = 60, subdiv = 3, @name = "Shell", location = new object[] { 0, 0, 120 } });
        AddModelingStep(ctx, a1, "deform", null, new { type = "bend", axis = "x", angle = 60, factor = 0.5, subdivs = 2, on = "Shell" });
        AddModelingStep(ctx, a1, "remesh", null, new { voxel_size = 4, on = "Shell" });
        AddModelingStep(ctx, a1, "decimate", null, new { ratio = 0.35, on = "Shell" });
        AddModelingStep(ctx, a1, "bisect", null, new { normal = new object[] { 0, 0, 1 }, offset = 0, clear_inner = false, on = "Shell" });
        AddModelingStep(ctx, a1, "vcolor", null, new { color = new object[] { 0.1, 0.5, 0.9 }, low = new object[] { 0.2, 0.2, 0.2 }, high = new object[] { 0.9, 0.9, 0.9 }, axis = "z", sun = new object[] { 0.4, 0.7, 0.9 }, shadow = new object[] { 0.1, 0.1, 0.2 }, ambient = 0.35, steps = 8, ao = 1, faces = "all", multiply = false, on = "Shell" });
        AddModelingStep(ctx, a1, "mat", "shell_mat", new { @name = "shell_mat", color = new object[] { 0.3, 0.6, 0.9 }, metallic = 0.2, roughness = 0.4, alpha = 1, transmission = 0, double_sided = false, on = "Shell" });
        AddModelingStep(ctx, a1, "box", "Plinth", new { size = new object[] { 120, 120, 20 }, @name = "Plinth", location = new object[] { 0, 0, 10 }, m = 0 });
        AddModelingStep(ctx, a1, "box", "Cap", new { size = new object[] { 40, 40, 40 }, @name = "Cap", location = new object[] { 0, 0, 180 }, m = 1 });
        AddModelingStep(ctx, a1, "group", null, new { path = "stress/root", @name = new object[] { "Shell", "Plinth", "Cap" } });
        const string b1 = "/Game/Tests/UE5_0/HS_Prop_Stress_Convex_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, a1, b1);
        VerifyIrSnapshot(ctx, a1);
        VerifyIrSnapshot(ctx, b1);
        const string a2 = "/Game/Tests/UE5_0/HS_Prop_Stress_None_A";
        ApplyModelingCreate(ctx, a2, Array.Empty<object>(), new Dictionary<string, object?>
        {
            ["settings"] = new Dictionary<string, object?> { ["collision"] = "none" },
        });
        AddModelingStep(ctx, a2, "icosphere", "Shell", new { radius = 60, subdiv = 3, @name = "Shell", location = new object[] { 0, 0, 120 } });
        AddModelingStep(ctx, a2, "deform", null, new { type = "bend", axis = "x", angle = 60, factor = 0.5, subdivs = 2, on = "Shell" });
        AddModelingStep(ctx, a2, "remesh", null, new { voxel_size = 4, on = "Shell" });
        AddModelingStep(ctx, a2, "decimate", null, new { ratio = 0.35, on = "Shell" });
        AddModelingStep(ctx, a2, "bisect", null, new { normal = new object[] { 0, 0, 1 }, offset = 0, clear_inner = false, on = "Shell" });
        AddModelingStep(ctx, a2, "vcolor", null, new { color = new object[] { 0.1, 0.5, 0.9 }, low = new object[] { 0.2, 0.2, 0.2 }, high = new object[] { 0.9, 0.9, 0.9 }, axis = "z", sun = new object[] { 0.4, 0.7, 0.9 }, shadow = new object[] { 0.1, 0.1, 0.2 }, ambient = 0.35, steps = 8, ao = 1, faces = "all", multiply = false, on = "Shell" });
        AddModelingStep(ctx, a2, "mat", "shell_mat", new { @name = "shell_mat", color = new object[] { 0.3, 0.6, 0.9 }, metallic = 0.2, roughness = 0.4, alpha = 1, transmission = 0, double_sided = false, on = "Shell" });
        AddModelingStep(ctx, a2, "box", "Plinth", new { size = new object[] { 120, 120, 20 }, @name = "Plinth", location = new object[] { 0, 0, 10 }, m = 0 });
        AddModelingStep(ctx, a2, "box", "Cap", new { size = new object[] { 40, 40, 40 }, @name = "Cap", location = new object[] { 0, 0, 180 }, m = 1 });
        AddModelingStep(ctx, a2, "group", null, new { path = "stress/root", @name = new object[] { "Shell", "Plinth", "Cap" } });
        const string b2 = "/Game/Tests/UE5_0/HS_Prop_Stress_None_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, a2, b2);
        VerifyIrSnapshot(ctx, a2);
        VerifyIrSnapshot(ctx, b2);
    }
}
