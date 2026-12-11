// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 191 - Image Authoring Noise (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: noise
// A/B compares Type / Seed / Scale / Octaves / Name. The random source
// is explicit; a missing Seed is refused with E013 (canonicalIR case).
// Mis-touch comparison is present on both questions (user instruction):
// each one seeds / diffs its baseline under TestRuns/<version>/<asset>.json
// and also asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_Noise : ITestCase
{
    public string Name => "Image Authoring Noise (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 191;

    public async Task Run(TestContext ctx)
    {
        AssertNoiseEnumDeclaredInUE(ctx);
        BuildQ1_FBM(ctx);
        BuildQ2_Scale2D(ctx);

        await Task.CompletedTask;
    }

    // The UE UENUM is the single source of truth for Noise.Type: the bridge
    // must expose it so the DSL layer can recognize its members.
    private static void AssertNoiseEnumDeclaredInUE(TestContext ctx)
    {
        var r = EditorCall(ctx, "list_enums", new { });
        var enums = r["response"]?["enums"]?.AsArray();
        ctx.AssertTrue(enums is { Count: > 0 },
            "list_enums: UE must expose its DSL-visible UENUMs");
        bool found = false;
        if (enums != null)
        {
            foreach (var e in enums)
            {
                if (e?["name"]?.GetValue<string>() != "EForgeMindNoiseType") continue;
                found = true;
                var members = e["members"]?.AsArray();
                var names = members?.Select(m => m?["name"]?.GetValue<string>() ?? "").ToArray() ?? Array.Empty<string>();
                ctx.AssertTrue(names.Contains("Value") && names.Contains("FBM"),
                    "EForgeMindNoiseType must declare Value and FBM");
            }
        }
        ctx.AssertTrue(found, "list_enums: EForgeMindNoiseType must be declared on the UE side");
    }

    // Q1: FBM noise - Seed=17 / Scale=0.08 / Octaves=4 in A/B.
    private static void BuildQ1_FBM(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Noise_FBM_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            Array.Empty<object>(), null, "apply canvas Noise_FBM_A");
        AddImageStep(ctx, a, "noise", "Grain", new
        {
            type = "FBM",
            seed = 17,
            scale = 0.08,
            octaves = 4,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("noise") && text.Contains("FBM"),
            "Noise_FBM_A: noise op with Type=FBM missing from canonical IR");
        ctx.AssertTrue(text.Contains("17") && text.Contains("0.08") && text.Contains("4"),
            "Noise_FBM_A: Seed=17 / Scale=0.08 / Octaves=4 must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/Noise_FBM_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Noise_FBM_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: non-uniform scale - the scalar and the two-component Scale forms
    // must not normalize into the same value; the IR preserves the array
    // form verbatim (the executor consumes the scalar reading, the stored
    // canonical IR keeps the declared shape).
    private static void BuildQ2_Scale2D(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Noise_Scale2D_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "Linear", new double[] { 0, 0, 0, 1 }, true),
            ImageOutput(false, true, "Masks"),
            Array.Empty<object>(), null, "apply canvas Noise_Scale2D_A");
        AddImageStep(ctx, a, "noise", "WoodGrain", new
        {
            type = "FBM",
            seed = 41,
            scale = new double[] { 0.02, 0.35 },
            octaves = 5,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("0.02") && text.Contains("0.35"),
            "Noise_Scale2D_A: the two-component Scale (0.02, 0.35) must enter canonical IR in array form");
        ctx.AssertTrue(!text.Contains("\"scale\": 0.08") && !text.Contains("\"scale\":0.08"),
            "Noise_Scale2D_A: the two-component Scale must not be normalized into the scalar form of Q1");

        const string b = "/Game/Tests/UE5_0/Noise_Scale2D_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Noise_Scale2D_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
