// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 200 - Image Authoring UE editor mode (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: UE editor mode
// Editor steps must write back into the canonical IR; UE only executes
// the IR and refreshes its cache. Both questions verify that parameter
// edits and whitelisted step additions round-trip through the IR.
// Mis-touch comparison is present on both questions (user instruction):
// each one seeds / diffs its baseline under TestRuns/<version>/<asset>.json
// and also asserts A-vs-B content equivalence.
// =========================================================================

public sealed class Image_EditorMode : ITestCase
{
    public string Name => "Image Authoring UE editor mode (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 200;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_ParamWriteBack(ctx);
        BuildQ2_WhitelistedAdd(ctx);

        await Task.CompletedTask;
    }

    // Q1: parameter editing writes back into the IR - Scale 0.08 → 0.12,
    // the re-apply rebuilds the cache, and the B-side IR with Scale=0.12
    // matches.
    private static void BuildQ1_ParamWriteBack(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Editor_Param_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            Array.Empty<object>(), null, "apply canvas Editor_Param_A");
        AddImageStep(ctx, a, "noise", "Grain", new
        {
            type = "FBM",
            seed = 17,
            scale = 0.08,
            octaves = 4,
        });
        string stepId = LastImageStepId(ctx, a);

        SetImageStepParam(ctx, a, stepId, "scale", 0.12,
            "Editor_Param_A: editor-mode Scale write-back (0.08 → 0.12)");

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("0.12") && !text.Contains("0.08"),
            "Editor_Param_A: the edited Scale=0.12 must be written back into the canonical IR (0.08 must be gone)");
        ctx.AssertTrue(text.Contains("17") && text.Contains("4"),
            "Editor_Param_A: Seed and Octaves must survive the parameter edit");

        const string b = "/Game/Tests/UE5_0/Editor_Param_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Editor_Param_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: whitelisted step addition - FillRect first, then Noise added in
    // editor mode; step count 2, order FillRect → Noise, other steps
    // unaffected.
    private static void BuildQ2_WhitelistedAdd(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Editor_AddStep_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Editor_AddStep_A");
        AddImageStep(ctx, a, "fill_rect", "Base", new
        {
            rect = new double[] { 0, 0, 512, 512 },
            color = new double[] { 0.2, 0.2, 0.2, 1 },
        });
        AddImageStep(ctx, a, "noise", "Grain", new
        {
            type = "FBM",
            seed = 5,
            scale = 0.1,
            octaves = 2,
        }, null, "Editor_AddStep_A: whitelisted Noise step added in editor mode");

        var steps = ListImageSteps(ctx, a)["response"]!;
        ctx.AssertTrue((steps["count"]?.GetValue<int>() ?? 0) == 2,
            "Editor_AddStep_A: the pipeline must hold exactly 2 steps after the whitelisted add");
        var array = steps["steps"]?.AsArray();
        string firstOp = array is { Count: 2 } ? array[0]["op"]?.ToString() ?? "" : "";
        string secondOp = array is { Count: 2 } ? array[1]["op"]?.ToString() ?? "" : "";
        ctx.AssertTrue(firstOp == "fill_rect" && secondOp == "noise",
            "Editor_AddStep_A: the order must be FillRect → Noise");

        const string b = "/Game/Tests/UE5_0/Editor_AddStep_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Editor_AddStep_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
