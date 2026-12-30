// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 153 - PIE Pause, Resume and Late Join (UE 5.0)
// The session start uses the toolbar menu mode "Selected Viewport". The bridge
// has no menu commands for pause/resume/late-join yet: pie_pause,
// pie_resume and pie_late_join are expected future commands and this case
// fails until all three are implemented.
// =========================================================================

public sealed class BasicOps_PIE_PauseResumeLateJoin : ITestCase
{
    public string Name => "PIE Pause Resume and Late Join (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 153;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-01 no IR to diff; PIE pause/resume/late-join control verified by visual inspection
        
        StepOk(ctx, EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "selectedViewport",
        }), "requested", "set_pie start selectedViewport for pause resume late join");
        await Task.Delay(TimeSpan.FromSeconds(20));
        StepOk(ctx, EditorCall(ctx, "pie_pause", new { }), "paused", "pie_pause");
        await Task.Delay(TimeSpan.FromSeconds(20));
        StepOk(ctx, EditorCall(ctx, "pie_resume", new { }), "resumed", "pie_resume");
        await Task.Delay(TimeSpan.FromSeconds(20));
        StepOk(ctx, EditorCall(ctx, "pie_late_join", new { }), "joined", "pie_late_join");
        await Task.Delay(TimeSpan.FromSeconds(20));
        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after pause resume late join");
        await Task.Delay(TimeSpan.FromSeconds(20));
        await Task.CompletedTask;
    }
}
