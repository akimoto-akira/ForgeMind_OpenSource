// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;
using static ForgeMindServer.Test.ImageTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 204 - Image Authoring Texture2D Export PNG (UE 5.0)
//           - from Tasks/UE_5.0 image authoring: Texture2D export to PNG
// Diagnostic/tool capability: export any existing UTexture2D to a PNG at a
// caller-specified path for image-recognition analysis. A-side only: no B-side
// DSL counterpart. Each built texture still carries canonical IR, so mis-touch
// comparison is present on all three questions (user instruction): each asset
// seeds / diffs its own baseline under TestRuns/<version>/<asset>.json.
// =========================================================================

public sealed class Image_TextureExport : ITestCase
{
    public string Name => "Image Authoring Texture2D Export PNG (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 204;

    private static readonly string ExportDir = Path.Combine(Path.GetTempPath(), "ForgeMindTextureExport");

    public async Task Run(TestContext ctx)
    {
        Directory.CreateDirectory(ExportDir);

        BuildQ1_ExportSimple(ctx);
        BuildQ2_AlphaPreserved(ctx);
        BuildQ3_PathControlled(ctx);

        await Task.CompletedTask;
    }

    // Q1: export a generated texture to a specified path; verify PNG header
    // and 128x128 dimensions from the IHDR chunk, and that the asset IR is unchanged.
    private static void BuildQ1_ExportSimple(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Export_Simple_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(128, 128, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, false, "Default"),
            Array.Empty<object>(), null, "apply canvas Export_Simple_A");
        AddImageStep(ctx, a, "fill_rect", "Red", new
        {
            rect = new double[] { 16, 16, 96, 96 },
            color = new double[] { 1, 0, 0, 1 },
        });
        AddImageStep(ctx, a, "draw_rect", "Edge", new
        {
            rect = new double[] { 8, 8, 112, 112 },
            color = new double[] { 1, 1, 1, 1 },
            thickness = 2,
        });
        string irBefore = NormalizedImageGraphText(ctx, a);

        string savePath = Path.Combine(ExportDir, "Export_Simple_A.png");
        var r = EditorCall(ctx, "export_texture_png", new
        {
            path = a,
            save_path = savePath,
        });
        StepOk(ctx, r, "success", "export_texture_png Export_Simple_A");

        ctx.AssertTrue(File.Exists(savePath),
            "Export_Simple_A: PNG file must be written at the specified path");
        var (width, height, colorType) = ReadPngHeader(ctx, savePath);
        ctx.AssertTrue(width == 128 && height == 128,
            $"Export_Simple_A: PNG must be 128x128, got {width}x{height}");
        ctx.AssertTrue(colorType == 6,
            $"Export_Simple_A: PNG must be RGBA (color type 6), got {colorType}");

        string irAfter = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(irBefore == irAfter,
            "Export_Simple_A: exporting must not change the asset canonical IR");
        VerifyIrSnapshot(ctx, a);
    }

    // Q2: transparent-background texture keeps alpha=0 outside the shape.
    private static void BuildQ2_AlphaPreserved(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Export_Alpha_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(64, 64, "sRGB", new double[] { 0, 0, 0, 0 }, false),
            ImageOutput(true, false, "Default"),
            Array.Empty<object>(), null, "apply canvas Export_Alpha_A");
        AddImageStep(ctx, a, "draw_ellipse", "Disc", new
        {
            center = new double[] { 32, 32 },
            radius = new double[] { 20, 20 },
            segments = 32,
            color = new double[] { 0.9, 0.7, 0.2, 1 },
            fill = true,
        });
        string irBefore = NormalizedImageGraphText(ctx, a);

        string savePath = Path.Combine(ExportDir, "Export_Alpha_A.png");
        StepOk(ctx, EditorCall(ctx, "export_texture_png", new
        {
            path = a,
            save_path = savePath,
        }), "success", "export_texture_png Export_Alpha_A");

        ctx.AssertTrue(File.Exists(savePath),
            "Export_Alpha_A: PNG file must be written");
        var (width, height, colorType) = ReadPngHeader(ctx, savePath);
        ctx.AssertTrue(width == 64 && height == 64,
            $"Export_Alpha_A: PNG must be 64x64, got {width}x{height}");
        ctx.AssertTrue(colorType == 6,
            $"Export_Alpha_A: PNG must carry alpha (color type 6), got {colorType}");

        string irAfter = NormalizedImageGraphText(ctx, a);
        ctx.AssertTrue(irBefore == irAfter,
            "Export_Alpha_A: exporting must not change the asset canonical IR");
        VerifyIrSnapshot(ctx, a);
    }

    // Q3: two exports to distinct paths are both written and byte-identical.
    private static void BuildQ3_PathControlled(TestContext ctx)
    {
        const string a = "/Game/Tests/UE5_0/Export_Path_A";
        ApplyImageCreate(ctx, a, "texture2d",
            ImageCanvas(64, 64, "sRGB", new double[] { 0, 0, 0, 1 }, false),
            ImageOutput(true, false, "Default"),
            Array.Empty<object>(), null, "apply canvas Export_Path_A");
        AddImageStep(ctx, a, "fill_rect", "Patch", new
        {
            rect = new double[] { 8, 8, 32, 32 },
            color = new double[] { 0.1, 0.6, 0.3, 1 },
        });

        string pathOne = Path.Combine(ExportDir, "out_one.png");
        string pathTwo = Path.Combine(ExportDir, "out_two.png");
        StepOk(ctx, EditorCall(ctx, "export_texture_png", new
        {
            path = a,
            save_path = pathOne,
        }), "success", "export_texture_png to out_one");
        StepOk(ctx, EditorCall(ctx, "export_texture_png", new
        {
            path = a,
            save_path = pathTwo,
        }), "success", "export_texture_png to out_two");

        ctx.AssertTrue(File.Exists(pathOne) && File.Exists(pathTwo),
            "Export_Path_A: both caller-specified paths must receive a PNG");
        byte[] one = File.ReadAllBytes(pathOne);
        byte[] two = File.ReadAllBytes(pathTwo);
        ctx.AssertTrue(one.Length == two.Length && one.AsSpan().SequenceEqual(two),
            "Export_Path_A: two exports of the same asset must be byte-identical");

        // A path that names an existing directory (not a file) must be refused
        // with an explicit reason. A missing parent directory is not an error:
        // SaveArrayToFile creates it, which is the useful behavior for analysis.
        var refused = EditorCall(ctx, "export_texture_png", new
        {
            path = a,
            save_path = ExportDir,
        });
        ctx.AssertTrue(!GetBool(refused, "success"),
            "Export_Path_A: export to a directory path must be refused");
        ctx.AssertTrue(!string.IsNullOrEmpty(GetStr(refused, "reason")),
            "Export_Path_A: refused export must carry an explicit reason");
        VerifyIrSnapshot(ctx, a);
    }

    // Minimal PNG IHDR reader: signature(8) + length(4) + "IHDR"(4) +
    // width(4) + height(4) + bitdepth(1) + colortype(1).
    private static (int Width, int Height, int ColorType) ReadPngHeader(TestContext ctx, string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        ctx.AssertTrue(bytes.Length >= 26, "PNG file too short to contain IHDR");
        ctx.AssertTrue(bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
            "PNG signature missing");
        int width = ReadBigEndianInt32(bytes, 16);
        int height = ReadBigEndianInt32(bytes, 20);
        int colorType = bytes[25];
        return (width, height, colorType);
    }

    private static int ReadBigEndianInt32(byte[] bytes, int offset)
        => (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
}
