// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// No. 150 - PIE Parameters and Net Mode (UE 5.0)
// The toolbar Play menu exposes Net Mode and Number of Players as menu-level
// choices. Both are expressed through set_pie: `mode` names the Net Mode choice
// and `numPlayers` carries the player count.
//
// Accidental-touch comparison (spec section 9): this case drives PIE session and
// play settings commands only - it creates no asset, so there is no IR structure
// to snapshot. A VerifyIrSnapshot baseline would be empty or wrong, which is
// worse than no comparison, so the visual-pass marker inside Run is used instead.
// =========================================================================

public sealed class BasicOps_PIE_ParamsNetMode : ITestCase
{
    public string Name => "PIE Parameters and Net Mode (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 150;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-01 no IR to diff; this case drives PIE session and saved play settings only and creates no asset, so the visual pass is recorded here instead of a VerifyIrSnapshot baseline

        var listenServerStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "ListenServer",
            numPlayers = 3,
        });
        StepOk(ctx, listenServerStart, "requested", "set_pie start ListenServer");
        ctx.AssertTrue(GetStr(listenServerStart, "mode") == "ListenServer",
            "set_pie start ListenServer -> mode echo must be ListenServer");
        ctx.AssertTrue(GetStr(listenServerStart, "netMode") == "ListenServer",
            "set_pie start ListenServer -> netMode must be ListenServer");
        ctx.AssertTrue(listenServerStart?["response"]?["numPlayers"]?.GetValue<int>() == 3,
            "set_pie start ListenServer -> numPlayers must be 3");
        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after ListenServer");
        await Task.Delay(TimeSpan.FromSeconds(10));

        var clientStart = EditorCall(ctx, "set_pie", new
        {
            action = "start",
            mode = "Client",
            numPlayers = 3,
        });
        StepOk(ctx, clientStart, "requested", "set_pie start Client");
        ctx.AssertTrue(GetStr(clientStart, "mode") == "Client",
            "set_pie start Client -> mode echo must be Client");
        ctx.AssertTrue(GetStr(clientStart, "netMode") == "Client",
            "set_pie start Client -> netMode must be Client");
        ctx.AssertTrue(clientStart?["response"]?["numPlayers"]?.GetValue<int>() == 3,
            "set_pie start Client -> numPlayers must be 3");
        await Task.Delay(TimeSpan.FromSeconds(10));

        StepOk(ctx, EditorCall(ctx, "set_pie", new { action = "stop" }), "requested", "set_pie stop after Client");
        await Task.Delay(TimeSpan.FromSeconds(10));

        await Task.CompletedTask;
    }
}
