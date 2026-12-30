// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 178 - PIE Play Menu Network Mode Matrix (UE 5.0)
// Covers the "Net Mode" submenu of the "Multiplayer Options" section of the
// toolbar Play menu. Net Mode is now expressed as a set_pie mode value, and
// Number of Players is carried by numPlayers.
// [VISUAL-PASS] 2026-12-07 no IR to diff; net-mode requests checked via requested/netMode flags
// =========================================================================

public sealed class BasicOps_PIE_PlayMenuNetMode : ITestCase
{
    public string Name => "PIE Play Menu Network Mode Matrix (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 178;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // Cleanup precondition; a redundant stop reports requested=false.
        EditorCall(ctx, "set_pie", new { action = "stop" });

        var standaloneStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "Standalone",
            numPlayers = 2,
        });
        StepOk(ctx, standaloneStart, "requested", "set_pie start Standalone");
        ctx.AssertTrue(GetStr(standaloneStart, "netMode") == "Standalone",
            "set_pie start Standalone -> netMode must be Standalone");
        await Task.Delay(TimeSpan.FromSeconds(10));
        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after Standalone");

        var listenServerStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "ListenServer",
            numPlayers = 2,
        });
        StepOk(ctx, listenServerStart, "requested", "set_pie start ListenServer");
        ctx.AssertTrue(GetStr(listenServerStart, "netMode") == "ListenServer",
            "set_pie start ListenServer -> netMode must be ListenServer");
        await Task.Delay(TimeSpan.FromSeconds(10));
        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after ListenServer");

        var clientStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "Client",
            numPlayers = 2,
        });
        StepOk(ctx, clientStart, "requested", "set_pie start Client");
        ctx.AssertTrue(GetStr(clientStart, "netMode") == "Client",
            "set_pie start Client -> netMode must be Client");
        await Task.Delay(TimeSpan.FromSeconds(10));
        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after Client");

        await Task.CompletedTask;
    }
}
