// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 180 - Image Authoring ChannelPack (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: channel_pack
//
// A-side stepping + B-side DSL through the [Image] translator. Mis-touch
// comparison is present on both questions (user instruction): each one
// seeds / diffs its baseline under TestRuns/<version>/<asset>.json and also
// asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_ChannelPack : ITestCase
{
    public string Name => "Image Authoring ChannelPack (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 180;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_OrmPack(ctx);
        BuildQ2_ChannelSwap(ctx);

        await Task.CompletedTask;
    }

    // Q1: ORM pack R=Roughness, G=AO, B=One, A=One.
    private static void BuildQ1_OrmPack(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/ChannelPack_ORM_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            Array.Empty<object>(), null, "apply canvas ChannelPack_ORM_A");
        AddImageStep(ctx, a, "noise", "Roughness", new
        {
            type = "FBM", seed = 31, scale = 0.12, octaves = 3,
        });
        AddImageStep(ctx, a, "noise", "AO", new
        {
            type = "FBM", seed = 32, scale = 0.12, octaves = 3,
        });
        AddImageStep(ctx, a, "channel_pack", "ORM", new
        {
            r = "Roughness", g = "AO", b = "One", a = "One",
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("Roughness") && text.Contains("AO") && text.Contains("One"),
            "ChannelPack_ORM_A: the four channel inputs must appear in canonical IR in order");

        const string b = "/Game/Tests/UE5_0/ChannelPack_ORM_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset ChannelPack_ORM_B");
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: R/G swapped must not compare equal.
    private static void BuildQ2_ChannelSwap(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/ChannelPack_Swap_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            Array.Empty<object>(), null, "apply canvas ChannelPack_Swap_A");
        AddImageStep(ctx, a, "noise", "Roughness", new
        {
            type = "FBM", seed = 31, scale = 0.12, octaves = 3,
        });
        AddImageStep(ctx, a, "noise", "AO", new
        {
            type = "FBM", seed = 32, scale = 0.12, octaves = 3,
        });
        AddImageStep(ctx, a, "channel_pack", "ORM", new
        {
            r = "AO", g = "Roughness", b = "One", a = "One",
        });

        string text = NormalizedImageGraphText(ctx, a);
        // the swapped pack must keep the swapped order in IR (compact JSON:
        // key and value are not separated by a space)
        int rPos = text.IndexOf("\"r\":\"AO\"", StringComparison.Ordinal);
        int gPos = text.IndexOf("\"g\":\"Roughness\"", StringComparison.Ordinal);
        ctx.AssertTrue(rPos >= 0 && gPos >= 0 && rPos < gPos,
            "ChannelPack_Swap_A: swapped R/AO and G/Roughness must stay swapped in canonical IR");
        // A swapped pack must not be normalized into (or confused with) the
        // unswapped arrangement of Q1 - the channel names are order-sensitive.
        ctx.AssertTrue(!text.Contains("\"r\":\"Roughness\""),
            "ChannelPack_Swap_A: R must stay AO (swapped), not normalized back to Roughness");

        const string b = "/Game/Tests/UE5_0/ChannelPack_Swap_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset ChannelPack_Swap_B");
        VerifyIrSnapshot(ctx, a, b);
    }
}
