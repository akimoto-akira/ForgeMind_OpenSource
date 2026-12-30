// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 167 - Screenshot High Res (UE 5.0)
//
// Covers the capture surface: take_screenshot in whole-editor-window mode
// (editor=true, the default - all panels included) and viewport-only mode
// (editor=false), plus the assumed high_res_shot command for a high-resolution
// viewport capture.
// No IR to snapshot: the case creates no asset and screenshots carry no IR,
// so a VerifyIrSnapshot baseline would be empty or wrong - the visual pass is
// recorded instead.
// =========================================================================

public sealed class BasicOps_ScreenshotHighRes : ITestCase
{
    public string Name => "Screenshot High Res (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 167;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-06 no IR to diff; this case drives screenshot capture commands only and creates no asset, so the visual pass is recorded here instead of a VerifyIrSnapshot baseline
        StepOk(ctx, EditorCall(ctx, "take_screenshot", new
        {
            show_ui = true,
            save_path = "BasicOps167_Screenshot.png",
            add_filename_suffix = true,
        }), "requested", "take_screenshot");

        StepOk(ctx, EditorCall(ctx, "high_res_shot", new
        {
            resX = 512,
            resY = 512,
            filename = "BasicOps167_HighRes.png",
        }), "requested", "high_res_shot");

        StepOk(ctx, EditorCall(ctx, "take_screenshot", new
        {
            editor = false,
            show_ui = false,
            save_path = "BasicOps167_Viewport.png",
            add_filename_suffix = false,
        }), "requested", "take_screenshot viewport-only");

        await Task.CompletedTask;
    }
}
