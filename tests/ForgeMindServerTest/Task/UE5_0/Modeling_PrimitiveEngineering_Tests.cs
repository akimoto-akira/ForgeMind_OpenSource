// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface engineering primitives (UE 5.0). Gear / ArcTube /
// Tube / Thread / Text3D are parameterized primitives, 1:1 with Sculta, not
// pre-built category assets. Gear / Thread / Text3D have no UE modeling
// counterpart: they fail E015 as written; the IR-level A/B assertion is
// unaffected. Bezier / Nurbs emit named paths that Tube / Sweep / Deform
// consume by name.
public sealed class Modeling_PrimitiveEngineering : ITestCase
{
    public string Name => "Modeling Primitive Engineering (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 210;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_Gear(ctx);
        BuildQ2_ArcTube(ctx);
        BuildQ3_TubePath(ctx);
        BuildQ4_Thread(ctx);
        BuildQ5_Text3D(ctx);
        BuildQ6_Text3DCJKRotation(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_Gear(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Gear_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "gear", "Pinion", new { teeth = 18, module = 4, height = 20, bore = 10, name = "Pinion" });
        // Gear is a parameterized generator (any teeth/module combination), not
        // a named finished asset. Every param participates in A/B: changing
        // teeth makes the canonical IR non-equivalent. No UE op -> E015 is legal.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Gear_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Gear_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_ArcTube(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Arc_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "arc_tube", "Frame", new { center = new double[] { 0, 0, 105 }, rx = 50, rz = 105, start = -90, end = 90, radius = 4, name = "Frame" });
        // Sculta arc_tube is an XZ elliptical arc in degrees; start=-90/end=90
        // are made explicit here (door-frame example). All six params land in IR.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Arc_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Arc_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_TubePath(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Tube_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "bezier", "Spine", new { name = "Spine", points = new[] { new double[] { -200, 0, 20 }, new double[] { -100, 20, 30 }, new double[] { 0, 0, 40 }, new double[] { 100, -20, 30 }, new double[] { 200, 0, 20 } }, segs = 24 });
        AddModelingStep(ctx, a, "tube", "Rail", new { path = "Spine", radius = 4, name = "Rail" });
        // A named path is a pool resource: Bezier / Nurbs produce it and Tube /
        // Sweep / Deform(Type:"curve") consume it by name. Path names and part
        // names share the same reference pool. Statement order is preserved.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Tube_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Tube_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_Thread(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Thread_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "thread", "Stud", new { r0 = 12, r1 = 12, pitch = 2.5, turns = 6, name = "Stud" });
        // R0 != R1 yields a tapered thread (Sculta helix, radius along the
        // axis); changing pitch or turns makes the canonical IR non-equivalent.
        // No UE op -> E015 is legal.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Thread_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Thread_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ5_Text3D(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Prim_Text_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "text3d", "Label", new { text = "FORGE", height = 40, depth = 8, name = "Label" });
        // Glyph realization is the executor's responsibility: font policy never
        // enters IR, only the text string and size params. No UE counterpart:
        // E015 as written is legal; silently emitting an approximate box is not.
        const string b = "/Game/Tests/UE5_0/HS_Prim_Text_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_Text_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ6_Text3DCJKRotation(TestContext ctx)
    {
        // Mixed CJK/CJK-ext glyphs exercise the font asset's fallback faces
        // (font policy is executor-side, not in IR), and a non-zero rotation
        // exercises the euler-angle orientation path. Both sides carry the
        // same params.
        const string a = "/Game/Tests/UE5_0/HS_Prim_TextCJK_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "text3d", "Label", new
        {
            text = "中E日한", height = 40, depth = 8,
            rotation = new double[] { 0, 0, 90 }, name = "Label"
        });
        const string b = "/Game/Tests/UE5_0/HS_Prim_TextCJK_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Prim_TextCJK_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
