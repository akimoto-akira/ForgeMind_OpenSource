// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

public sealed class Modeling_LargeArchitecture : ITestCase
{
    public string Name => "Modeling Large Architecture (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 229;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Modern(ctx);
        BuildQ2_Chinese(ctx);
        BuildQ3_Bridge(ctx);
        BuildQ4_ArchBridge(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Modern(TestContext ctx)
    {
        // 1 - Complete free-form building (modern complex)
        const string a = "/Game/Tests/UE5_0/HS_Arch_Modern_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Site", new { size = new object[] { 3000, 2400, 60 }, @name = "Site", location = new object[] { 0, 0, 30 }, m = 0 });
        AddModelingStep(ctx, a, "box", "Podium", new { size = new object[] { 1400, 1200, 40 }, @name = "Podium", location = new object[] { 0, 0, 80 }, m = 1 });
        AddModelingStep(ctx, a, "box", "MainTower", new { size = new object[] { 420, 420, 900 }, @name = "MainTower", location = new object[] { -400, 0, 550 }, m = 1 });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "vertical", width = 6, segments = 2, on = "MainTower" });
        AddModelingStep(ctx, a, "box", "_Entry", new { size = new object[] { 120, 100, 220 }, @name = "_Entry", location = new object[] { -400, -210, 200 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Entry", on = "MainTower" });
        AddModelingStep(ctx, a, "box", "_Window1", new { size = new object[] { 80, 60, 120 }, @name = "_Window1", location = new object[] { -520, -210, 600 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Window1", on = "MainTower" });
        AddModelingStep(ctx, a, "box", "_Window2", new { size = new object[] { 80, 60, 120 }, @name = "_Window2", location = new object[] { -280, -210, 600 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Window2", on = "MainTower" });
        AddModelingStep(ctx, a, "box", "Crown", new { size = new object[] { 80, 80, 30 }, @name = "Crown", location = new object[] { -400, 0, 1015 }, m = 2 });
        AddModelingStep(ctx, a, "radial", null, new { count = 8, radius = 200, axis = "z", on = "Crown" });
        AddModelingStep(ctx, a, "box", "RoofPlant", new { size = new object[] { 200, 160, 80 }, @name = "RoofPlant", location = new object[] { -400, 0, 1070 }, m = 2 });
        AddModelingStep(ctx, a, "box", "Parapet", new { size = new object[] { 460, 20, 60 }, @name = "Parapet", location = new object[] { -400, -220, 1050 }, m = 2 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Parapet" });
        AddModelingStep(ctx, a, "box", "Annex", new { size = new object[] { 300, 300, 520 }, @name = "Annex", location = new object[] { 500, 0, 340 }, m = 1 });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 4, segments = 2, on = "Annex" });
        AddModelingStep(ctx, a, "box", "SkyBridge", new { size = new object[] { 900, 160, 60 }, @name = "SkyBridge", location = new object[] { 50, 0, 620 }, m = 2 });
        AddModelingStep(ctx, a, "box", "AnnexCol", new { size = new object[] { 40, 40, 520 }, @name = "AnnexCol", location = new object[] { 660, -140, 360 }, m = 1 });
        AddModelingStep(ctx, a, "array", null, new { count = 4, step = new object[] { 0, 90, 0 }, on = "AnnexCol" });
        AddModelingStep(ctx, a, "cylinder", "ArcadeCol", new { radius = 18, height = 260, segments = 32, axis = "z", @name = "ArcadeCol", location = new object[] { -600, -560, 230 }, m = 1 });
        AddModelingStep(ctx, a, "array", null, new { count = 9, step = new object[] { 150, 0, 0 }, on = "ArcadeCol" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "ArcadeCol" });
        AddModelingStep(ctx, a, "box", "Canopy", new { size = new object[] { 500, 240, 20 }, @name = "Canopy", location = new object[] { -400, -340, 300 }, m = 3 });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "outer_rim", width = 4, segments = 2, on = "Canopy" });
        AddModelingStep(ctx, a, "box", "Road", new { size = new object[] { 2800, 100, 20 }, @name = "Road", location = new object[] { 0, -1000, 70 }, m = 0 });
        AddModelingStep(ctx, a, "array", null, new { count = 3, step = new object[] { 0, 180, 0 }, on = "Road" });
        AddModelingStep(ctx, a, "box", "Terrace", new { size = new object[] { 400, 300, 25 }, @name = "Terrace", location = new object[] { 500, 600, 72 }, m = 0 });
        AddModelingStep(ctx, a, "cylinder", "Lamp", new { radius = 6, height = 160, segments = 16, axis = "z", @name = "Lamp", location = new object[] { -1190, -880, 150 }, m = 3 });
        AddModelingStep(ctx, a, "array", null, new { count = 8, step = new object[] { 340, 0, 0 }, on = "Lamp" });
        AddModelingStep(ctx, a, "align", null, new { axis = "z", mode = "min", value = 0, on = "Site" });
        AddModelingStep(ctx, a, "align", null, new { axis = "z", mode = "min", value = 60, on = "Podium" });
        AddModelingStep(ctx, a, "on_base", null, new { @base = "Podium", on = "Annex" });
        AddModelingStep(ctx, a, "unwrap", null, new { angle = 45, margin = 0.01, on = "Canopy" });
        AddModelingStep(ctx, a, "tangents", null, new { mode = "mikk", origin = new object[] { 0, 0, 0 }, axis = "z", on = "MainTower" });
        AddModelingStep(ctx, a, "smooth", null, new { angle = 35, weighted = true, on = "ArcadeCol" });
        AddModelingStep(ctx, a, "mat", "concrete", new { @name = "concrete", color = new object[] { 0.75, 0.75, 0.72 }, metallic = 0, roughness = 0.8, on = "Site" });
        AddModelingStep(ctx, a, "mat", "steel", new { @name = "steel", color = new object[] { 0.55, 0.58, 0.62 }, metallic = 0.9, roughness = 0.25, on = "MainTower" });
        AddModelingStep(ctx, a, "group", null, new { path = "campus/east/wing3/level2", @name = new object[] { "MainTower", "Crown", "RoofPlant", "Parapet" } });
        AddModelingStep(ctx, a, "group", null, new { path = "campus/east/wing3/level1", @name = new object[] { "Annex", "SkyBridge", "AnnexCol" } });
        AddModelingStep(ctx, a, "group", null, new { path = "campus/site", @name = new object[] { "Site", "Podium", "ArcadeCol", "Canopy", "Road", "Terrace", "Lamp" } });
        const string b = "/Game/Tests/UE5_0/HS_Arch_Modern_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
        CaptureModelViews(ctx, a, "Modern");
    }

    private static void BuildQ2_Chinese(TestContext ctx)
    {
        // 2 - Complete Chinese-style building (double-eaved hip-and-gable main hall)
        const string a = "/Game/Tests/UE5_0/HS_Arch_Chinese_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "BaseLower", new { size = new object[] { 1200, 800, 40 }, @name = "BaseLower", location = new object[] { 0, 0, 20 }, m = 0 });
        AddModelingStep(ctx, a, "box", "BaseUpper", new { size = new object[] { 1120, 720, 30 }, @name = "BaseUpper", location = new object[] { 0, 0, 65 }, m = 0 });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "top_rim", width = 5, segments = 2, on = "BaseUpper" });
        AddModelingStep(ctx, a, "box", "Step", new { size = new object[] { 160, 40, 20 }, @name = "Step", location = new object[] { 0, -420, 10 }, m = 0 });
        AddModelingStep(ctx, a, "array", null, new { count = 4, step = new object[] { 0, -40, -10 }, on = "Step" });
        AddModelingStep(ctx, a, "box", "Balustrade", new { size = new object[] { 1200, 20, 50 }, @name = "Balustrade", location = new object[] { 0, -390, 90 }, m = 0 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Balustrade" });
        AddModelingStep(ctx, a, "box", "Post", new { size = new object[] { 20, 20, 80 }, @name = "Post", location = new object[] { -560, -390, 105 }, m = 0 });
        AddModelingStep(ctx, a, "array", null, new { count = 12, step = new object[] { 100, 0, 0 }, on = "Post" });
        AddModelingStep(ctx, a, "cylinder", "Plinth", new { radius = 18, height = 12, segments = 24, axis = "z", @name = "Plinth", location = new object[] { -480, -280, 86 }, m = 0 });
        AddModelingStep(ctx, a, "array", null, new { count = 6, step = new object[] { 192, 0, 0 }, on = "Plinth" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Plinth" });
        AddModelingStep(ctx, a, "cylinder", "Column", new { radius = 14, height = 280, segments = 24, axis = "z", @name = "Column", location = new object[] { -480, -280, 230 }, m = 1 });
        AddModelingStep(ctx, a, "array", null, new { count = 6, step = new object[] { 192, 0, 0 }, on = "Column" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Column" });
        AddModelingStep(ctx, a, "box", "Architrave", new { size = new object[] { 1120, 30, 28 }, @name = "Architrave", location = new object[] { 0, -280, 380 }, m = 1 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Architrave" });
        AddModelingStep(ctx, a, "box", "TieBeam", new { size = new object[] { 1160, 40, 18 }, @name = "TieBeam", location = new object[] { 0, 0, 410 }, m = 1 });
        AddModelingStep(ctx, a, "box", "Dougong", new { size = new object[] { 60, 60, 24 }, @name = "Dougong", location = new object[] { -480, -280, 430 }, m = 1 });
        AddModelingStep(ctx, a, "array", null, new { count = 6, step = new object[] { 192, 0, 0 }, on = "Dougong" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Dougong" });
        AddModelingStep(ctx, a, "box", "DougongArm", new { size = new object[] { 90, 90, 18 }, @name = "DougongArm", location = new object[] { -480, -280, 455 }, m = 1 });
        AddModelingStep(ctx, a, "array", null, new { count = 6, step = new object[] { 192, 0, 0 }, on = "DougongArm" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "DougongArm" });
        AddModelingStep(ctx, a, "loft", "LowerRoof", new { sections = new object[] { new object[] { 0, new object[] { new object[] { 640, 440 }, new object[] { -640, 440 }, new object[] { -640, -440 }, new object[] { 640, -440 } } }, new object[] { 90, new object[] { new object[] { 520, 340 }, new object[] { -520, 340 }, new object[] { -520, -340 }, new object[] { 520, -340 } } } }, t = 0, @name = "LowerRoof", location = new object[] { 0, 0, 470 }, m = 2 });
        AddModelingStep(ctx, a, "box", "Rafter", new { size = new object[] { 30, 440, 30 }, @name = "Rafter", location = new object[] { -600, -220, 475 }, m = 1 });
        AddModelingStep(ctx, a, "array", null, new { count = 13, step = new object[] { 100, 0, 0 }, on = "Rafter" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Rafter" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "outer_rim", width = 6, segments = 2, on = "LowerRoof" });
        AddModelingStep(ctx, a, "box", "UpperWall", new { size = new object[] { 760, 460, 240 }, @name = "UpperWall", location = new object[] { 0, 0, 650 }, m = 1 });
        AddModelingStep(ctx, a, "box", "UpperArchitrave", new { size = new object[] { 820, 520, 24 }, @name = "UpperArchitrave", location = new object[] { 0, 0, 780 }, m = 1 });
        AddModelingStep(ctx, a, "loft", "UpperRoof", new { sections = new object[] { new object[] { 0, new object[] { new object[] { 500, 340 }, new object[] { -500, 340 }, new object[] { -500, -340 }, new object[] { 500, -340 } } }, new object[] { 110, new object[] { new object[] { 360, 220 }, new object[] { -360, 220 }, new object[] { -360, -220 }, new object[] { 360, -220 } } } }, t = 0, @name = "UpperRoof", location = new object[] { 0, 0, 800 }, m = 2 });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "outer_rim", width = 6, segments = 2, on = "UpperRoof" });
        AddModelingStep(ctx, a, "box", "MainRidge", new { size = new object[] { 680, 30, 45 }, @name = "MainRidge", location = new object[] { 0, 0, 925 }, m = 2 });
        AddModelingStep(ctx, a, "box", "Chiwen", new { size = new object[] { 30, 30, 120 }, @name = "Chiwen", location = new object[] { -330, 0, 955 }, m = 2 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "x", on = "Chiwen" });
        AddModelingStep(ctx, a, "box", "HipRidge", new { size = new object[] { 24, 360, 30 }, @name = "HipRidge", location = new object[] { -360, 0, 845 }, m = 2 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "x", on = "HipRidge" });
        AddModelingStep(ctx, a, "box", "_Door", new { size = new object[] { 60, 20, 180 }, @name = "_Door", location = new object[] { 0, -231, 190 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Door", on = "UpperWall" });
        AddModelingStep(ctx, a, "box", "Lattice", new { size = new object[] { 80, 20, 120 }, @name = "Lattice", location = new object[] { -240, -231, 220 }, m = 1 });
        AddModelingStep(ctx, a, "array", null, new { count = 3, step = new object[] { 240, 0, 0 }, on = "Lattice" });
        AddModelingStep(ctx, a, "text3d", "Plaque", new { text = "太和", height = 40, depth = 6, @name = "Plaque", location = new object[] { 0, -235, 720 }, m = 3 });
        AddModelingStep(ctx, a, "align", null, new { axis = "z", mode = "min", value = 0, on = "BaseLower" });
        AddModelingStep(ctx, a, "align", null, new { axis = "x", mode = "center", value = 0, on = "UpperRoof" });
        AddModelingStep(ctx, a, "unwrap", null, new { angle = 45, margin = 0.01, on = "LowerRoof" });
        AddModelingStep(ctx, a, "tangents", null, new { mode = "radial", origin = new object[] { 0, 0, 0 }, axis = "z", on = "Column" });
        AddModelingStep(ctx, a, "smooth", null, new { angle = 35, weighted = true, on = "LowerRoof" });
        AddModelingStep(ctx, a, "mat", "stone", new { @name = "stone", color = new object[] { 0.8, 0.78, 0.74 }, metallic = 0, roughness = 0.85, on = "BaseLower" });
        AddModelingStep(ctx, a, "mat", "timber", new { @name = "timber", color = new object[] { 0.55, 0.12, 0.1 }, metallic = 0, roughness = 0.6, on = "Column" });
        AddModelingStep(ctx, a, "mat", "glaze", new { @name = "glaze", color = new object[] { 0.25, 0.45, 0.28 }, metallic = 0.1, roughness = 0.35, on = "UpperRoof" });
        AddModelingStep(ctx, a, "group", null, new { path = "palace/hall/base", @name = new object[] { "BaseLower", "BaseUpper", "Step", "Balustrade", "Post" } });
        AddModelingStep(ctx, a, "group", null, new { path = "palace/hall/frame", @name = new object[] { "Plinth", "Column", "Architrave", "TieBeam", "Dougong", "DougongArm", "Rafter" } });
        AddModelingStep(ctx, a, "group", null, new { path = "palace/hall/roof", @name = new object[] { "LowerRoof", "UpperWall", "UpperArchitrave", "UpperRoof", "MainRidge", "Chiwen", "HipRidge", "Plaque" } });
        const string b = "/Game/Tests/UE5_0/HS_Arch_Chinese_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
        CaptureModelViews(ctx, a, "Chinese");
    }

    private static void BuildQ3_Bridge(TestContext ctx)
    {
        // 3 - Bridge (modern twin-tower cable-stayed bridge)
        const string a = "/Game/Tests/UE5_0/HS_Arch_Bridge_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "AbutmentL", new { size = new object[] { 240, 400, 246 }, @name = "AbutmentL", location = new object[] { -1000, 0, 123 }, m = 0 });
        AddModelingStep(ctx, a, "box", "AbutmentR", new { size = new object[] { 240, 400, 246 }, @name = "AbutmentR", location = new object[] { 1000, 0, 123 }, m = 0 });
        AddModelingStep(ctx, a, "box", "PileCap", new { size = new object[] { 180, 420, 50 }, @name = "PileCap", location = new object[] { -500, 0, 25 }, m = 0 });
        AddModelingStep(ctx, a, "array", null, new { count = 3, step = new object[] { 500, 0, 0 }, on = "PileCap" });
        AddModelingStep(ctx, a, "cylinder", "Pier", new { radius = 36, height = 220, segments = 40, axis = "z", @name = "Pier", location = new object[] { -500, -140, 155 }, m = 0 });
        AddModelingStep(ctx, a, "array", null, new { count = 3, step = new object[] { 500, 0, 0 }, on = "Pier" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Pier" });
        AddModelingStep(ctx, a, "box", "PylonLeg", new { size = new object[] { 80, 80, 540 }, @name = "PylonLeg", location = new object[] { -500, -160, 390 }, m = 1 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "PylonLeg" });
        AddModelingStep(ctx, a, "box", "PylonLegR", new { size = new object[] { 80, 80, 540 }, @name = "PylonLegR", location = new object[] { 500, -160, 390 }, m = 1 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "PylonLegR" });
        AddModelingStep(ctx, a, "box", "PylonBeam", new { size = new object[] { 90, 380, 40 }, @name = "PylonBeam", location = new object[] { -500, 0, 560 }, m = 1 });
        AddModelingStep(ctx, a, "box", "PylonBeamR", new { size = new object[] { 90, 380, 40 }, @name = "PylonBeamR", location = new object[] { 500, 0, 560 }, m = 1 });
        AddModelingStep(ctx, a, "box", "PylonCap", new { size = new object[] { 100, 400, 24 }, @name = "PylonCap", location = new object[] { -500, 0, 670 }, m = 1 });
        AddModelingStep(ctx, a, "box", "PylonCapR", new { size = new object[] { 100, 400, 24 }, @name = "PylonCapR", location = new object[] { 500, 0, 670 }, m = 1 });
        AddModelingStep(ctx, a, "box", "Deck", new { size = new object[] { 2000, 320, 48 }, @name = "Deck", location = new object[] { 0, 0, 270 }, m = 1 });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "outer_rim", width = 6, segments = 2, on = "Deck" });
        AddModelingStep(ctx, a, "box", "Pavement", new { size = new object[] { 2000, 300, 12 }, @name = "Pavement", location = new object[] { 0, 0, 300 }, m = 0 });
        AddModelingStep(ctx, a, "box", "Guardrail", new { size = new object[] { 2000, 16, 70 }, @name = "Guardrail", location = new object[] { 0, -152, 335 }, m = 2 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Guardrail" });
        AddModelingStep(ctx, a, "box", "ExpansionJoint", new { size = new object[] { 120, 360, 20 }, @name = "ExpansionJoint", location = new object[] { 0, 0, 312 }, m = 2 });
        AddModelingStep(ctx, a, "bezier", "StayPathL", new { @name = "StayPathL", points = new object[] { new object[] { -500, -160, 620 }, new object[] { -700, -160, 300 } }, segs = 24 });
        AddModelingStep(ctx, a, "tube", "StayL", new { path = "StayPathL", radius = 4, @name = "StayL", location = new object[] { 0, 0, 0 }, m = 2 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "x", on = "StayL" });
        AddModelingStep(ctx, a, "bezier", "StayPathR", new { @name = "StayPathR", points = new object[] { new object[] { 500, -160, 620 }, new object[] { 700, -160, 300 } }, segs = 24 });
        AddModelingStep(ctx, a, "tube", "StayR", new { path = "StayPathR", radius = 4, @name = "StayR", location = new object[] { 0, 0, 0 }, m = 2 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "x", on = "StayR" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "StayL" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "StayR" });
        // Main-span stays: from each pylon top inward toward mid-span.
        AddModelingStep(ctx, a, "bezier", "StayPathInL", new { @name = "StayPathInL", points = new object[] { new object[] { -500, -160, 620 }, new object[] { -150, -160, 300 } }, segs = 24 });
        AddModelingStep(ctx, a, "tube", "StayInL", new { path = "StayPathInL", radius = 4, @name = "StayInL", location = new object[] { 0, 0, 0 }, m = 2 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "x", on = "StayInL" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "StayInL" });
        AddModelingStep(ctx, a, "box", "ApproachL", new { size = new object[] { 400, 320, 48 }, @name = "ApproachL", location = new object[] { -1200, 0, 270 }, m = 1 });
        AddModelingStep(ctx, a, "box", "ApproachR", new { size = new object[] { 400, 320, 48 }, @name = "ApproachR", location = new object[] { 1200, 0, 270 }, m = 1 });
        AddModelingStep(ctx, a, "cylinder", "DeckLamp", new { radius = 5, height = 120, segments = 16, axis = "z", @name = "DeckLamp", location = new object[] { -800, -150, 360 }, m = 2 });
        AddModelingStep(ctx, a, "array", null, new { count = 9, step = new object[] { 200, 0, 0 }, on = "DeckLamp" });
        AddModelingStep(ctx, a, "align", null, new { axis = "z", mode = "min", value = 0, on = "PileCap" });
        AddModelingStep(ctx, a, "align", null, new { axis = "x", mode = "center", value = 0, on = "Deck" });
        AddModelingStep(ctx, a, "tangents", null, new { mode = "mikk", origin = new object[] { 0, 0, 0 }, axis = "z", on = "PylonLeg" });
        AddModelingStep(ctx, a, "smooth", null, new { angle = 35, weighted = true, on = "Deck" });
        AddModelingStep(ctx, a, "mat", "concrete", new { @name = "concrete", color = new object[] { 0.72, 0.72, 0.7 }, metallic = 0, roughness = 0.8, on = "Deck" });
        AddModelingStep(ctx, a, "mat", "cable", new { @name = "cable", color = new object[] { 0.35, 0.38, 0.42 }, metallic = 0.85, roughness = 0.3, on = "StayL" });
        AddModelingStep(ctx, a, "group", null, new { path = "bridge/substructure", @name = new object[] { "AbutmentL", "AbutmentR", "PileCap", "Pier" } });
        AddModelingStep(ctx, a, "group", null, new { path = "bridge/superstructure", @name = new object[] { "PylonLeg", "PylonLegR", "PylonBeam", "PylonBeamR", "PylonCap", "PylonCapR", "Deck", "Pavement", "Guardrail", "ExpansionJoint" } });
        AddModelingStep(ctx, a, "group", null, new { path = "bridge/cables", @name = new object[] { "StayL", "StayR", "StayInL", "DeckLamp", "ApproachL", "ApproachR" } });
        const string b = "/Game/Tests/UE5_0/HS_Arch_Bridge_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
        CaptureModelViews(ctx, a, "Bridge");
    }

    private static void BuildQ4_ArchBridge(TestContext ctx)
    {
        // 4 - Arch bridge (traditional five-arch stone bridge)
        const string a = "/Game/Tests/UE5_0/HS_Arch_ArchBridge_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "AbutmentL", new { size = new object[] { 180, 320, 220 }, @name = "AbutmentL", location = new object[] { -620, 0, 110 }, m = 0 });
        AddModelingStep(ctx, a, "box", "AbutmentR", new { size = new object[] { 180, 320, 220 }, @name = "AbutmentR", location = new object[] { 620, 0, 110 }, m = 0 });
        AddModelingStep(ctx, a, "box", "Pier", new { size = new object[] { 90, 340, 140 }, @name = "Pier", location = new object[] { -400, 0, 70 }, m = 0 });
        AddModelingStep(ctx, a, "array", null, new { count = 4, step = new object[] { 200, 0, 0 }, on = "Pier" });
        AddModelingStep(ctx, a, "cone", "Cutwater", new { r0 = 45, r1 = 0, height = 90, segments = 24, @name = "Cutwater", location = new object[] { -400, -170, 70 }, m = 0 });
        AddModelingStep(ctx, a, "array", null, new { count = 4, step = new object[] { 200, 0, 0 }, on = "Cutwater" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Cutwater" });
        AddModelingStep(ctx, a, "box", "BridgeBody", new { size = new object[] { 1200, 240, 180 }, @name = "BridgeBody", location = new object[] { 0, 0, 220 }, m = 0 });
        AddModelingStep(ctx, a, "cylinder", "_A1", new { radius = 70, height = 300, segments = 32, axis = "y", @name = "_A1", location = new object[] { -500, 0, 130 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_A1", on = "BridgeBody" });
        AddModelingStep(ctx, a, "cylinder", "_A2", new { radius = 70, height = 300, segments = 32, axis = "y", @name = "_A2", location = new object[] { -300, 0, 130 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_A2", on = "BridgeBody" });
        AddModelingStep(ctx, a, "cylinder", "_A3", new { radius = 70, height = 300, segments = 32, axis = "y", @name = "_A3", location = new object[] { -100, 0, 130 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_A3", on = "BridgeBody" });
        AddModelingStep(ctx, a, "cylinder", "_A4", new { radius = 70, height = 300, segments = 32, axis = "y", @name = "_A4", location = new object[] { 100, 0, 130 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_A4", on = "BridgeBody" });
        AddModelingStep(ctx, a, "cylinder", "_A5", new { radius = 70, height = 300, segments = 32, axis = "y", @name = "_A5", location = new object[] { 300, 0, 130 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_A5", on = "BridgeBody" });
        AddModelingStep(ctx, a, "arc_tube", "ArchRing", new { center = new object[] { 0, 0, 0 }, rx = 74, rz = 74, start = 0, end = 180, radius = 8, @name = "ArchRing", location = new object[] { -500, -120, 130 }, m = 1 });
        AddModelingStep(ctx, a, "array", null, new { count = 5, step = new object[] { 200, 0, 0 }, on = "ArchRing" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "ArchRing" });
        AddModelingStep(ctx, a, "box", "Deck", new { size = new object[] { 1420, 260, 20 }, @name = "Deck", location = new object[] { 0, 0, 320 }, m = 1 });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "outer_rim", width = 4, segments = 2, on = "Deck" });
        AddModelingStep(ctx, a, "box", "Parapet", new { size = new object[] { 1420, 16, 60 }, @name = "Parapet", location = new object[] { 0, -122, 360 }, m = 1 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Parapet" });
        AddModelingStep(ctx, a, "box", "Baluster", new { size = new object[] { 16, 16, 90 }, @name = "Baluster", location = new object[] { -680, -122, 385 }, m = 1 });
        AddModelingStep(ctx, a, "array", null, new { count = 15, step = new object[] { 96, 0, 0 }, on = "Baluster" });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "y", on = "Baluster" });
        AddModelingStep(ctx, a, "box", "Bank", new { size = new object[] { 160, 260, 20 }, @name = "Bank", location = new object[] { -780, 0, 40 }, m = 0 });
        AddModelingStep(ctx, a, "mirror", null, new { axis = "x", on = "Bank" });
        AddModelingStep(ctx, a, "box", "ApproachStep", new { size = new object[] { 120, 200, 20 }, @name = "ApproachStep", location = new object[] { -860, 0, 20 }, m = 0 });
        AddModelingStep(ctx, a, "array", null, new { count = 3, step = new object[] { -60, 0, 20 }, on = "ApproachStep" });
        AddModelingStep(ctx, a, "align", null, new { axis = "z", mode = "min", value = 0, on = "AbutmentL" });
        AddModelingStep(ctx, a, "align", null, new { axis = "x", mode = "center", value = 0, on = "BridgeBody" });
        AddModelingStep(ctx, a, "tangents", null, new { mode = "mikk", origin = new object[] { 0, 0, 0 }, axis = "y", on = "BridgeBody" });
        AddModelingStep(ctx, a, "smooth", null, new { angle = 35, weighted = true, on = "ArchRing" });
        AddModelingStep(ctx, a, "mat", "granite", new { @name = "granite", color = new object[] { 0.68, 0.66, 0.62 }, metallic = 0, roughness = 0.85, on = "BridgeBody" });
        AddModelingStep(ctx, a, "mat", "coping", new { @name = "coping", color = new object[] { 0.78, 0.76, 0.72 }, metallic = 0, roughness = 0.7, on = "Deck" });
        AddModelingStep(ctx, a, "group", null, new { path = "bridge/stone/foundation", @name = new object[] { "AbutmentL", "AbutmentR", "Pier", "Cutwater", "Bank", "ApproachStep" } });
        AddModelingStep(ctx, a, "group", null, new { path = "bridge/stone/arches", @name = new object[] { "BridgeBody", "ArchRing" } });
        AddModelingStep(ctx, a, "group", null, new { path = "bridge/stone/deck", @name = new object[] { "Deck", "Parapet", "Baluster" } });
        const string b = "/Game/Tests/UE5_0/HS_Arch_ArchBridge_B";
        ApplyDsl(ctx, "");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
        CaptureModelViews(ctx, a, "ArchBridge");
    }

    // Visual reference views for this case. The AI names the exact PNG path
    // for every angle; the bridge must honor it instead of a fixed directory.
    private static readonly (string Suffix, double Yaw, double Pitch)[] ModelViews =
    [
        ("iso",   -45.0, -20.0),
        ("front",  90.0, -12.0),
        ("top",   -45.0, -65.0),
    ];

    private static void CaptureModelViews(TestContext ctx, string assetPath, string viewName)
    {
        foreach (var (suffix, yaw, pitch) in ModelViews)
        {
            string viewPath = $@"D:\ForgeMind\TestRuns\Views\229_{viewName}_{suffix}.png";
            var view = EditorCall(ctx, "inspect_model_view", new
            {
                path = assetPath,
                save_path = viewPath,
                orbit = new { yaw, pitch },
            });
            StepOk(ctx, view, "success", $"inspect_model_view {viewName} {suffix}");
            string actualViewPath = GetStr(view, "path").Replace('\\', '/');
            string expectedViewPath = viewPath.Replace('\\', '/');
            ctx.AssertTrue(string.Equals(actualViewPath, expectedViewPath, StringComparison.OrdinalIgnoreCase),
                $"inspect_model_view must honor the AI-chosen save_path (expected '{expectedViewPath}', got '{actualViewPath}')");
        }
    }
}
