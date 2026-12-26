// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface booleans (UE 5.0). Add / Cut / Intersect are 1:1
// with Sculta. A tool primitive is declared as an underscore-prefixed local
// part, then consumed in place by the boolean; At positions the tool before
// the operation. Both sides are compared at canonical IR; non-intersecting
// tools are reported honestly, never approximated silently.
public sealed class Modeling_Boolean : ITestCase
{
    public string Name => "Modeling Boolean (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 212;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_CutDoor(ctx);
        BuildQ2_AddAndAt(ctx);
        BuildQ3_NonIntersecting(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_CutDoor(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Bool_Door_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Wall", new { size = new double[] { 1000, 20, 250 }, name = "Wall" });
        AddModelingStep(ctx, a, "box", "_DoorCut", new { size = new double[] { 100, 40, 210 }, name = "_DoorCut", location = new double[] { 0, 0, 105 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_DoorCut", on = "Wall" });
        // The underscore prefix marks a local part; after the boolean it is
        // consumed and no independent tool remains in the part set. The cut
        // step is still recorded in IR regardless of geometric truth.
        const string b = "/Game/Tests/UE5_0/HS_Bool_Door_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Bool_Door_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_AddAndAt(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Bool_AddInt_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Plate", new { size = new double[] { 100, 60, 8 }, name = "Plate" });
        AddModelingStep(ctx, a, "cylinder", "Boss", new { radius = 12, height = 20, segments = 16, name = "Boss", location = new double[] { 0, 0, 14 } });
        AddModelingStep(ctx, a, "add", null, new { target = "Boss", on = "Plate" });
        AddModelingStep(ctx, a, "cylinder", "_Bore", new { radius = 6, height = 40, segments = 16, name = "_Bore" });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Bore", at = new double[] { 0, 0, 14 }, on = "Plate" });
        // At is the tool placement of a boolean statement (Sculta at=): the
        // same tool reference can be reused at multiple locations via At.
        // add / cut / intersect op names match Sculta verbatim; this question's
        // transcribed statements use add and cut as written in the doc.
        const string b = "/Game/Tests/UE5_0/HS_Bool_AddInt_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Bool_AddInt_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_NonIntersecting(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Bool_Miss_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Body", new { size = new double[] { 100, 100, 100 }, name = "Body" });
        AddModelingStep(ctx, a, "box", "_Cut", new { size = new double[] { 40, 40, 40 }, name = "_Cut", location = new double[] { 500, 0, 0 } });
        AddModelingStep(ctx, a, "cut", null, new { target = "_Cut", on = "Body" });
        // The tool lies completely outside the body. An honest no-change
        // result is legal; an E016 refusal for unreliable execution is also
        // legal. Silently fabricating an approximate cut is NOT legal (Sculta
        // strict mode). Geometric correctness needs user visual review.
        const string b = "/Game/Tests/UE5_0/HS_Bool_Miss_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Bool_Miss_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }
}
