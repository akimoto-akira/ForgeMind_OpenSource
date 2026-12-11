// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 196 - Image Authoring Voronoi (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: voronoi
// A/B compares Seed / Scale / Feature / Name. Mis-touch comparison is
// present on both questions (user instruction): each one seeds / diffs its
// baseline under TestRuns/<version>/<asset>.json and also asserts A-vs-B
// content equivalence.
// =========================================================================

public sealed class Image_Voronoi : ITestCase
{
    public string Name => "Image Authoring Voronoi (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 196;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_DistanceToEdge(ctx);
        BuildQ2_CellId(ctx);

        await Task.CompletedTask;
    }

    // Q1: distance-to-edge feature - Seed / Scale / Feature in A/B.
    private static void BuildQ1_DistanceToEdge(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Voronoi_Edge_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            Array.Empty<object>(), null, "apply canvas Voronoi_Edge_A");
        AddImageStep(ctx, a, "voronoi", "Pores", new
        {
            seed = 42,
            scale = 0.04,
            feature = "DistanceToEdge",
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("voronoi") && text.Contains("DistanceToEdge"),
            "Voronoi_Edge_A: voronoi op with Feature=DistanceToEdge missing from canonical IR");
        ctx.AssertTrue(text.Contains("42") && text.Contains("0.04"),
            "Voronoi_Edge_A: Seed=42 / Scale=0.04 must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/Voronoi_Edge_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Voronoi_Edge_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: cell-id feature - a different Feature must not compare equal.
    private static void BuildQ2_CellId(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Voronoi_Cell_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            Array.Empty<object>(), null, "apply canvas Voronoi_Cell_A");
        AddImageStep(ctx, a, "voronoi", "Cells", new
        {
            seed = 43,
            scale = 0.06,
            feature = "CellId",
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("CellId") && text.Contains("43") && text.Contains("0.06"),
            "Voronoi_Cell_A: Feature=CellId with Seed=43 / Scale=0.06 must enter canonical IR");
        ctx.AssertTrue(!text.Contains("DistanceToEdge"),
            "Voronoi_Cell_A: Feature=CellId must not be normalized into Feature=DistanceToEdge (different features are not equivalent)");

        const string b = "/Game/Tests/UE5_0/Voronoi_Cell_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Voronoi_Cell_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
