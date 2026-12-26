// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface bevel and edge selectors (UE 5.0). Bevel(Edges,
// Width, Segments=1, On) is 1:1 with Sculta; selectors are semantic names
// with zero integer vertex indices and are preserved verbatim in IR. Failed
// bevels fall back or refuse honestly, never silently approximated.
public sealed class Modeling_Bevel : ITestCase
{
    public string Name => "Modeling Bevel (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 213;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_All(ctx);
        BuildQ2_StructuralSelectors(ctx);
        BuildQ3_SharpSeamBetween(ctx);
        BuildQ4_OrderSemantics(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_All(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Bev_All_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Box", new { size = new double[] { 100, 100, 100 }, name = "Box" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 3, segments = 1, on = "Box" });
        // The selector value is kept verbatim (all is never translated to
        // another form). Segments=1 is made explicit; omitting Segments on the
        // DSL side is the same canonical value.
        const string b = "/Game/Tests/UE5_0/HS_Bev_All_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Bev_All_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_StructuralSelectors(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Bev_Sel_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Top", new { size = new double[] { 200, 100, 20 }, name = "Top", location = new double[] { 0, 0, 40 } });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "top_rim", width = 2, segments = 3, on = "Top" });
        AddModelingStep(ctx, a, "cylinder", "Column", new { radius = 40, height = 300, segments = 16, name = "Column" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "vertical", width = 1, segments = 1, on = "Column" });
        // The four structural selectors (vertical / top_rim / bottom_rim /
        // outer_rim) are preserved verbatim. Selector semantics are geometric
        // facts (e.g. top_rim = top outer ring); hit-rule differences need
        // user visual review.
        const string b = "/Game/Tests/UE5_0/HS_Bev_Sel_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Bev_Sel_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_SharpSeamBetween(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Bev_Sel2_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Body", new { size = new double[] { 100, 100, 100 }, name = "Body" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "sharp", width = 2, on = "Body" });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "between(Body, _Trim)", width = 2, on = "Body" });
        AddModelingStep(ctx, a, "cylinder", "_Trim", new { radius = 10, height = 80, name = "_Trim", location = new double[] { 0, 0, 60 } });
        // sharp (dihedral threshold), seam and between(a,b) align verbatim
        // with Sculta, including the parenthesized selector form. between(Body,
        // _Trim) references a real part declared on both sides, so the two
        // spaces carry identical statements and the output meshes agree.
        const string b = "/Game/Tests/UE5_0/HS_Bev_Sel2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Bev_Sel2_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ4_OrderSemantics(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Bev_Order_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Wall", new { size = new double[] { 1000, 20, 250 }, name = "Wall" });
        AddModelingStep(ctx, a, "box", "_DoorCut", new { size = new double[] { 100, 40, 210 }, name = "_DoorCut", location = new double[] { 0, 0, 105 } });
        AddModelingStep(ctx, a, "bevel", null, new { edges = "all", width = 2, segments = 2, on = "Wall" });
        AddModelingStep(ctx, a, "cut", null, new { target = "_DoorCut", on = "Wall" });
        // Bevel before cut. Bevel-then-cut and cut-then-bevel are NOT
        // equivalent in IR: step order participates in the comparison.
        // Re-evaluating a selector after the boolean is executor semantics;
        // IR only records declarations.
        const string b = "/Game/Tests/UE5_0/HS_Bev_Order_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Bev_Order_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
