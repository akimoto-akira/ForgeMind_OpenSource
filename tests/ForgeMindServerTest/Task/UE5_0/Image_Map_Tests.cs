// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 190 - Image Authoring Map (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: map
// Map is texture_set-only. A/B compares Role / Source / SRGB /
// Compression / Suffix and the maps order. Maps live in the maps
// section of the canonical payload and must exist at create time (a
// texture_set without maps is refused), so the A side declares the
// full pipeline + maps in one canonical apply.
// Mis-touch comparison is present on both questions (user instruction):
// each one seeds / diffs its baseline under TestRuns/<version>/<asset>.json
// and also asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_Map : ITestCase
{
    public string Name => "Image Authoring Map (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 190;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_BaseNormal(ctx);
        BuildQ2_RoleSwap(ctx);

        await Task.CompletedTask;
    }

    // Q1: base color + normal mapping - maps order, roles and suffixes in A/B.
    private static void BuildQ1_BaseNormal(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Map_BaseNormal_A";
        ApplyImageCreate(ctx, a, "texture_set",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["op"] = "fill_rect",
                    ["rect"] = new double[] { 0, 0, 512, 512 },
                    ["color"] = new double[] { 0.4, 0.3, 0.2, 1 },
                    ["name"] = "Color",
                },
                new Dictionary<string, object?>
                {
                    ["op"] = "noise",
                    ["type"] = "FBM",
                    ["seed"] = 4,
                    ["scale"] = 0.1,
                    ["octaves"] = 3,
                    ["name"] = "Height",
                },
                new Dictionary<string, object?>
                {
                    ["op"] = "height_to_normal",
                    ["source"] = "Height",
                    ["strength"] = 0.5,
                    ["name"] = "Normal",
                },
            },
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["role"] = "BaseColor",
                    ["source"] = "Color",
                    ["srgb"] = true,
                    ["suffix"] = "_D",
                },
                new Dictionary<string, object?>
                {
                    ["role"] = "Normal",
                    ["source"] = "Normal",
                    ["srgb"] = false,
                    ["compression"] = "Normalmap",
                    ["suffix"] = "_N",
                },
            },
            "apply texture_set Map_BaseNormal_A");

        string text = NormalizedImageGraphText(ctx, a);
        var roles = MapRolesInOrder(ctx, a);
        ctx.AssertTrue(roles.Length >= 2 && roles[0] == "BaseColor" && roles[1] == "Normal",
            "Map_BaseNormal_A: the maps array must keep its order (BaseColor before Normal)");
        ctx.AssertTrue(text.Contains("_D") && text.Contains("_N") && text.Contains("Normalmap"),
            "Map_BaseNormal_A: the map suffixes and compression must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/Map_BaseNormal_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Map_BaseNormal_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: role sensitivity - Role=AO must not compare equal to Role=BaseColor;
    // the output asset path stays out of A/B.
    private static void BuildQ2_RoleSwap(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Map_RoleSwap_A";
        ApplyImageCreate(ctx, a, "texture_set",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["op"] = "noise",
                    ["type"] = "FBM",
                    ["seed"] = 4,
                    ["scale"] = 0.1,
                    ["octaves"] = 3,
                    ["name"] = "Data",
                },
            },
            new object[]
            {
                new Dictionary<string, object?>
                {
                    ["role"] = "AO",
                    ["source"] = "Data",
                    ["srgb"] = false,
                    ["compression"] = "Masks",
                    ["suffix"] = "_AO",
                },
            },
            "apply texture_set Map_RoleSwap_A");

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("\"AO\"") && text.Contains("_AO"),
            "Map_RoleSwap_A: Role=AO with its suffix must enter canonical IR");
        ctx.AssertTrue(!text.Contains("\"BaseColor\""),
            "Map_RoleSwap_A: Role=AO must not be normalized into Role=BaseColor (different roles are not equivalent)");

        const string b = "/Game/Tests/UE5_0/Map_RoleSwap_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Map_RoleSwap_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
