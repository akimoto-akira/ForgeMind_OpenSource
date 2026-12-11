// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 193 - Image Authoring Source (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: source
// Source is an explicit per-asset input: a /Game/... UTexture2D asset reference
// with a sourceHash over that asset's BGRA8 pixels. The executor loads the
// asset; no disk file is touched by this pipeline. Both questions are positive
// A/B cases; sourceHash is semantic and preserved verbatim in canonical IR.
// Mis-touch comparison is present on both questions (user instruction): each
// one seeds / diffs its baseline under TestRuns/<version>/<asset>.json and
// also asserts A-vs-B content equivalence through crossMethodPath.
// =========================================================================

public sealed class Image_Source : ITestCase
{
    public string Name => "Image Authoring Source (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 193;

    // Source assets created by this case in the UE5_0 version folder.
    private const string SourceAsset = "/Game/Tests/UE5_0/T_Base";
    private const string SourceAssetAlt = "/Game/Tests/UE5_0/T_Alt";

    public async Task Run(TestContext ctx)
    {
        BuildQ1_External(ctx);
        BuildQ2_HashSensitive(ctx);

        await Task.CompletedTask;
    }

    // Creates a source texture asset with a deterministic fill and returns the
    // pixel sha256 the executor reports, so a Source step can declare a real hash.
    private static string CreateSourceAsset(TestContext ctx, string path, double[] color)
    {
        var payload = new Dictionary<string, object?>
        {
            ["assetType"] = "texture2d",
            ["path"] = path,
            ["mode"] = "create",
            ["save"] = true,
            ["definition"] = new Dictionary<string, object?>
            {
                ["canvas"] = ImageCanvas(64, 64, "sRGB", new double[] { 0, 0, 0, 1 }, false),
                ["output"] = ImageOutput(true, true, "Default"),
                ["pipeline"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["op"] = "fill_rect",
                        ["rect"] = new double[] { 0, 0, 64, 64 },
                        ["color"] = color,
                        ["name"] = "Base",
                    },
                },
            },
        };
        var response = EditorCall(ctx, "apply_asset_ir", payload);
        StepOk(ctx, response, "success", $"apply source texture {path}");
        string hash = GetStr(response, "sourceHash");
        ctx.AssertTrue(hash.StartsWith("sha256:", StringComparison.Ordinal),
            $"{path}: the source texture apply must report its pixel sha256");
        return hash;
    }

    // Q1: a UTexture2D asset as explicit input. The executor loads the asset,
    // verifies its pixel sha256 and only then lets the source enter the IR.
    private static void BuildQ1_External(TestContext ctx)
    {
        string hash = CreateSourceAsset(ctx, SourceAsset, new double[] { 0.2, 0.4, 0.6, 1 });
        const string a = "/Game/Tests/UE5_0/Source_External_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Source_External_A");
        AddImageStep(ctx, a, "source", "Base", new
        {
            path = SourceAsset,
            source_hash = hash,
            position = new double[] { 64, 64 },
            scale = 2.0,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("source_hash") || text.Contains("sourceHash"),
            "Source_External_A: sources[0].sourceHash missing from canonical IR");
        ctx.AssertTrue(text.Contains("T_Base") && text.Contains("Base"),
            "Source_External_A: Path and Name must enter canonical IR");
        ctx.AssertTrue(text.Contains("64") && text.Contains("2"),
            "Source_External_A: Position and Scale must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/Source_External_B";
        ApplyDsl(ctx, $$"""
[Image(Path = "/Game/Tests/UE5_0/Source_External_B", Mode = Create)]
public class Source_External_B
{
    AssetType = "texture2d";
    Canvas(Width: 512, Height: 512, ColorSpace: "sRGB", Background: (0,0,0,1), Tileable: false);
    Output(SRGB: true, MipGen: true, Compression: "Default");

    [Pipeline]
    void Build()
    {
        Source(Path: "{{SourceAsset}}", SourceHash: "{{hash}}", Position: (64,64), Scale: 2.0, Name: "Base");
    }
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Source_External_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: sourceHash is semantic - a different source asset carries a different
    // hash and must not normalize into the Q1 source. A/B both reference T_Alt
    // with its real hash; the assertion checks the hash is preserved verbatim.
    private static void BuildQ2_HashSensitive(TestContext ctx)
    {
        string altHash = CreateSourceAsset(ctx, SourceAssetAlt, new double[] { 0.8, 0.15, 0.1, 1 });
        const string a = "/Game/Tests/UE5_0/Source_Hash_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 512, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Source_Hash_A");
        AddImageStep(ctx, a, "source", "Alt", new
        {
            path = SourceAssetAlt,
            source_hash = altHash,
            position = new double[] { 128, 96 },
            scale = 0.5,
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("T_Alt") && text.Contains(altHash.Replace("sha256:", "")),
            "Source_Hash_A: the alternate source path and its real hash must enter canonical IR");
        ctx.AssertTrue(text.Contains("128") && text.Contains("0.5"),
            "Source_Hash_A: Position and Scale must enter canonical IR verbatim");
        ctx.AssertTrue(!text.Contains("T_Base"),
            "Source_Hash_A: the alternate source must not normalize into the Q1 source");

        const string b = "/Game/Tests/UE5_0/Source_Hash_B";
        ApplyDsl(ctx, $$"""
[Image(Path = "/Game/Tests/UE5_0/Source_Hash_B", Mode = Create)]
public class Source_Hash_B
{
    AssetType = "texture2d";
    Canvas(Width: 512, Height: 512, ColorSpace: "sRGB", Background: (0,0,0,1), Tileable: false);
    Output(SRGB: true, MipGen: true, Compression: "Default");

    [Pipeline]
    void Build()
    {
        Source(Path: "{{SourceAssetAlt}}", SourceHash: "{{altHash}}", Position: (128,96), Scale: 0.5, Name: "Alt");
    }
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Source_Hash_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
