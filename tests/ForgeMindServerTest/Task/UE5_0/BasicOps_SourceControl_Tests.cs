// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 173 - Source Control (UE 5.0)
//
// Covers source control queries through bridge commands: check whether source
// control is enabled, then query the state of the project file. The assertion
// is that the query succeeds; enabled/found are reported results, not pass criteria.
// [VISUAL-PASS] 2026-12-07 no IR to diff; source control queries checked via queried flag
// =========================================================================

public sealed class BasicOps_SourceControl : ITestCase
{
    public string Name => "Source Control (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 173;
    public bool RequiresOrderFilter => true;
    private const string ProjectPath =
        @"d:\ForgeMind\UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject";

    public async Task Run(TestContext ctx)
    {
        var enabled = EditorCall(ctx, "source_control_is_enabled", new { });
        StepOk(ctx, enabled, "queried", "source_control_is_enabled");
        ctx.Logger.Info(null, "[Test]     Source control enabled: {0}", GetBool(enabled, "enabled"));

        var state = EditorCall(ctx, "source_control_query_state", new { file = ProjectPath });
        StepOk(ctx, state, "queried", "source_control_query_state");
        ctx.Logger.Info(null, "[Test]     Source controlled: {0}, state: {1}",
            GetBool(state, "found"), GetStr(state, "state"));

        await Task.CompletedTask;
    }
}
