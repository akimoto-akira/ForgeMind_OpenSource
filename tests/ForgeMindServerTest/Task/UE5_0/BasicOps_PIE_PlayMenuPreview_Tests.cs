// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 174 - PIE Play Menu Preview Modes (UE 5.0)
// Covers the two preview modes of the toolbar Play menu that the earlier PIE
// cases leave out: "Mobile Preview ES3.1 (PIE)" and "VR Preview".
//
// The bridge maps menu-level mode values to the engine request fields:
//   mobilePreviewES31 -> MobilePreview + NewProcess
//   VRPreview         -> VRPreview + InProcess new editor window
//
// Engine scope note: PlayInVR_CanExecute requires a valid GEngine->XRSystem,
// and the mobile preview requires mobile preview support in the project. When
// the engine refuses to run those modes, that refusal is a valid FAIL signal.
// This case asserts the request path only.
// [VISUAL-PASS] 2026-12-07 no IR to diff; preview-mode requests checked via requested/mode flags
// =========================================================================

public sealed class BasicOps_PIE_PlayMenuPreview : ITestCase
{
    public string Name => "PIE Play Menu Preview Modes (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 174;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // Cleanup precondition; a redundant stop reports requested=false.
        EditorCall(ctx, "set_pie", new { action = "stop" });

        var mobileStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "mobilePreviewES31",
        });
        StepOk(ctx, mobileStart, "requested", "set_pie start mobilePreviewES31");
        ctx.AssertTrue(GetStr(mobileStart, "mode") == "mobilePreviewES31",
            "set_pie start -> mode echo must be mobilePreviewES31");
        await Task.Delay(TimeSpan.FromSeconds(10));

        // mobilePreviewES31 runs in a new process, so the editor has no
        // in-progress session to stop: a redundant stop legitimately reports
        // requested=false. Assert only that the command executed.
        var mobileStop = EditorCall(ctx, "set_pie", new { action = "stop" });
        ctx.Logger.Info(null, "[Test]     mobilePreview stop: requested={0}, note={1}",
            GetBool(mobileStop, "requested"), GetStr(mobileStop, "note"));
        await Task.Delay(TimeSpan.FromSeconds(1));
        var vrStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "VRPreview",
        });
        StepOk(ctx, vrStart, "requested", "set_pie start VRPreview");
        ctx.AssertTrue(GetStr(vrStart, "mode") == "VRPreview",
            "set_pie start -> mode echo must be VRPreview");
        await Task.Delay(TimeSpan.FromSeconds(10));

        // VRPreview is an in-process session, so the editor can stop it.
        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after VRPreview");
        await Task.Delay(TimeSpan.FromSeconds(1));
        await Task.CompletedTask;
    }
}
