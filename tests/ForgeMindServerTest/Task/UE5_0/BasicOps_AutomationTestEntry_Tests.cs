// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 169 - Automation Test Entry (UE 5.0)
//
// Covers the automation framework entry points through the bridge commands:
// list registered automation tests with a filter (the engine's default filter
// is Smoke, so "System.Core" matches the engine's own containers smoke test),
// then run the matching test by exact name.
// No IR to snapshot: the case creates no asset and drives the engine's
// automation framework only, so a VerifyIrSnapshot baseline would be empty or
// wrong - the visual pass is recorded instead.
// =========================================================================

public sealed class BasicOps_AutomationTestEntry : ITestCase
{
    public string Name => "Automation Test Entry (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 169;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-06 no IR to diff; this case drives automation framework list/run only and creates no asset, so the visual pass is recorded here instead of a VerifyIrSnapshot baseline

        StepOk(ctx, EditorCall(ctx, "automation_list_tests", new { filter = "System.Core" }),
            "found", "automation_list_tests System.Core");

        StepOk(ctx, EditorCall(ctx, "automation_run_tests", new { tests = new[] { "System.Core.Containers.Smoke" } }),
            "passed", "automation_run_tests System.Core.Containers.Smoke");

        await Task.CompletedTask;
    }
}
