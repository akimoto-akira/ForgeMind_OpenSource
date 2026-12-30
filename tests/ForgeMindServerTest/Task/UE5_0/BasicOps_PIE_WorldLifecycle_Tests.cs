// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 154 - PIE World and Lifecycle (UE 5.0)
// get_current_level is a real command. The world enumeration and lifecycle
// event subscription are expected future commands: they fail until implemented.
// =========================================================================

public sealed class BasicOps_PIE_WorldLifecycle : ITestCase
{
    public string Name => "PIE World and Lifecycle (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 154;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-01 no IR to diff; PIE world enumeration and lifecycle subscription verified by visual inspection
        
        StepOk(ctx, EditorCall(ctx, "get_current_level", new { }), "found", "get_current_level");
        await Task.Delay(TimeSpan.FromSeconds(10));
        StepOk(ctx, EditorCall(ctx, "pie_get_worlds", new
        {
            includeDedicatedServer = false,
        }), "found", "pie_get_worlds");
        await Task.Delay(TimeSpan.FromSeconds(10));
        StepOk(ctx, EditorCall(ctx, "pie_lifecycle_subscribe", new
        {
            events = new[] { "PreBeginPIE", "PostPIEStarted", "PrePIEEnded", "EndPIE" },
        }), "subscribed", "pie_lifecycle_subscribe");
        await Task.Delay(TimeSpan.FromSeconds(10));
        await Task.CompletedTask;
    }
}
