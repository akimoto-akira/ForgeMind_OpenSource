// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 194 - Image Authoring Text (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: text
// Text renders through UE's own Canvas/FCanvasTextItem path using an imported
// UFont asset; fontHash pins the font asset path. Both questions are positive
// A/B cases: FontPath / FontHash / Size / Color / Position are semantic and
// preserved. Mis-touch comparison is present on both questions (user
// instruction): each one seeds / diffs its baseline under
// TestRuns/<version>/<asset>.json and also asserts A-vs-B content equivalence.
// =========================================================================

public sealed class Image_Text : ITestCase
{
    public string Name => "Image Authoring Text (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 194;

    // UE default font asset from BaseEngine.ini (DefaultFontName).
    private const string FontPath = "/Engine/EngineFonts/Roboto";
    private static readonly string FontHash = "sha256:" + Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(FontPath))).ToLowerInvariant();

    public async Task Run(TestContext ctx)
    {
        BuildQ1_WithHash(ctx);
        BuildQ2_Size(ctx);

        await Task.CompletedTask;
    }

    // Q1: text with an explicit FontHash. Both sides render the same label.
    private static void BuildQ1_WithHash(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Text_Hash_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 256, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Text_Hash_A");
        AddImageStep(ctx, a, "text", "Label", new
        {
            text = "FORGEMIND",
            font_path = FontPath,
            font_hash = FontHash,
            size = 48,
            color = new double[] { 1, 1, 1, 1 },
            position = new double[] { 32, 48 },
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("FORGEMIND") && text.Contains(FontPath)
            && text.Contains(FontHash.Replace("sha256:", "")),
            "Text_Hash_A: text, font path and its hash must enter canonical IR");
        ctx.AssertTrue(text.Contains("32") && text.Contains("48"),
            "Text_Hash_A: Position must enter canonical IR");

        const string b = "/Game/Tests/UE5_0/Text_Hash_B";
        ApplyDsl(ctx, $$"""
[Image(Path = "/Game/Tests/UE5_0/Text_Hash_B", Mode = Create)]
public class Text_Hash_B
{
    AssetType = "texture2d";
    Canvas(Width: 512, Height: 256, ColorSpace: "sRGB", Background: (0,0,0,1), Tileable: false);
    Output(SRGB: true, MipGen: true, Compression: "Default");

    [Pipeline]
    void Build()
    {
        Text(Text: "FORGEMIND", FontPath: "{{FontPath}}", FontHash: "{{FontHash}}", Size: 48, Color: (1,1,1,1), Position: (32,48), Name: "Label");
    }
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Text_Hash_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }

    // Q2: a different Size carries different canonical IR and must not
    // normalize into Q1's Size. Both sides render the same label at size 64.
    private static void BuildQ2_Size(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Text_Size_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(512, 256, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, true, "Default"),
            Array.Empty<object>(), null, "apply canvas Text_Size_A");
        AddImageStep(ctx, a, "text", "Label", new
        {
            text = "FORGEMIND",
            font_path = FontPath,
            font_hash = FontHash,
            size = 64,
            color = new double[] { 1, 0.8, 0.2, 1 },
            position = new double[] { 64, 96 },
        });

        string text = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(text.Contains("64") && text.Contains("FORGEMIND"),
            "Text_Size_A: Size=64 and the label must enter canonical IR");
        ctx.AssertTrue(text.Contains("96"),
            "Text_Size_A: Position must enter canonical IR verbatim");
        ctx.AssertTrue(!text.Contains("\"size\":48") && !text.Contains("\"size\": 48"),
            "Text_Size_A: Size=64 must not normalize into Q1's Size=48");

        const string b = "/Game/Tests/UE5_0/Text_Size_B";
        ApplyDsl(ctx, $$"""
[Image(Path = "/Game/Tests/UE5_0/Text_Size_B", Mode = Create)]
public class Text_Size_B
{
    AssetType = "texture2d";
    Canvas(Width: 512, Height: 256, ColorSpace: "sRGB", Background: (0,0,0,1), Tileable: false);
    Output(SRGB: true, MipGen: true, Compression: "Default");

    [Pipeline]
    void Build()
    {
        Text(Text: "FORGEMIND", FontPath: "{{FontPath}}", FontHash: "{{FontHash}}", Size: 64, Color: (1,0.8,0.2,1), Position: (64,96), Name: "Label");
    }
}
""");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b }),
            "saved", "save_asset Text_Size_B");
        AssertImageGraphsEqual(ctx, a, b);
        VerifyIrSnapshot(ctx, a, b);
    }
}
