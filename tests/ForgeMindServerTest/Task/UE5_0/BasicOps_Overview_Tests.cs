// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 148 - Basic Editor Bridge Overview (UE 5.0)
// Exercises the three read-only handshake commands every later PIE case relies on:
// ping (transport), get_status (engine identity), get_current_level (editor world).
// =========================================================================

public sealed class BasicOps_Overview : ITestCase
{
    public string Name => "Basic Editor Bridge Overview (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 148;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-11-30 no IR to diff; ran UE5.0 148 by hand and checked every response in TestRuns/20261130_2005

        StepOk(ctx, EditorCall(ctx, "ping", new { }), "pong", "ping");

        var status = EditorCall(ctx, "get_status", new { });
        ctx.AssertTrue(GetStr(status, "engineVersion").Length > 0,
            "get_status -> engineVersion is empty");

        StepOk(ctx, EditorCall(ctx, "get_current_level", new { }), "found", "get_current_level");

        await Task.CompletedTask;
    }
}
