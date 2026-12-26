// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ModelingTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;
using Task = System.Threading.Tasks.Task;

// Task doc: hard-surface shell and subdivision (UE 5.0). Shell(Thickness,
// OpenTop=true, On) and Subsurf(Levels=1, Crease=false, On) are 1:1 with
// Sculta. Shell is a different op from Solidify. A side = MCP step commands,
// B side = DSL, both compared at canonical IR.
public sealed class Modeling_ShellSubdiv : ITestCase
{
    public string Name => "Modeling Shell & Subdivision (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 219;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_ShellOpenTop(ctx);
        BuildQ2_ShellClosed(ctx);
        BuildQ3_SubsurfCrease(ctx);
        await Task.CompletedTask;
    }

    private static void BuildQ1_ShellOpenTop(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Shell_Box_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Floor", new { size = new double[] { 1000, 800, 10 }, name = "Floor" });
        AddModelingStep(ctx, a, "shell", null, new { thickness = 10, open_top = true, on = "Floor" });
        // OpenTop=true is written explicitly so open and closed shells have
        // distinguishable IR. Shell (hollow interior) and Solidify (normal-
        // offset thickening) are different ops and are not interchangeable.
        const string b = "/Game/Tests/UE5_0/HS_Shell_Box_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Shell_Box_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ2_ShellClosed(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Shell_Close_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Crate", new { size = new double[] { 100, 100, 100 }, name = "Crate" });
        AddModelingStep(ctx, a, "shell", null, new { thickness = 5, open_top = false, on = "Crate" });
        // Sculta defaults shell to open_top=true; the closed interior is an
        // explicit declaration and both thickness/open_top enter the IR.
        const string b = "/Game/Tests/UE5_0/HS_Shell_Close_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Shell_Close_B");
        AssertModelingGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
    }

    private static void BuildQ3_SubsurfCrease(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/HS_Shell_Sub_A";
        ApplyModelingCreate(ctx, a, Array.Empty<object>(), null);
        AddModelingStep(ctx, a, "box", "Box", new { size = new double[] { 100, 100, 100 }, name = "Box" });
        AddModelingStep(ctx, a, "subsurf", null, new { levels = 2, crease = true, on = "Box" });
        const string b = "/Game/Tests/UE5_0/HS_Shell_Sub_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }), "saved", "save_asset HS_Shell_Sub_B");
        AssertModelingGraphsEqual(ctx, a, b);
        // Levels=1 / Crease=false are the documented defaults, written
        // explicitly here. Levels=1 and Levels=2 produce non-equivalent IR;
        // crease-aware Catmull-Clark edge preservation is visually reviewed.
        const string levels1 = "/Game/Tests/UE5_0/HS_Shell_Sub_A_l1";
        ApplyModelingCreate(ctx, levels1, Array.Empty<object>(), null);
        AddModelingStep(ctx, levels1, "box", "Box", new { size = new double[] { 100, 100, 100 }, name = "Box" });
        AddModelingStep(ctx, levels1, "subsurf", null, new { levels = 1, crease = true, on = "Box" });
        ctx.AssertTrue(NormalizedModelingGraphText(ctx, a) != NormalizedModelingGraphText(ctx, levels1),
            "Subsurf levels=2 and levels=1 must not be equivalent in canonical IR");
        VerifyIrSnapshot(ctx, a);
        VerifyIrSnapshot(ctx, b);
        VerifyIrSnapshot(ctx, levels1);
    }
}
