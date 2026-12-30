// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 170 - Automation Driver (UE 5.0)
//
// Covers the automation driver through the assumed bridge commands: create a
// driver, locate the main level editor window by a type path locator, then
// destroy the driver so the global Slate input routing is restored before any
// later case runs.
// No IR to snapshot: the case creates no asset and drives the Slate
// automation driver only, so a VerifyIrSnapshot baseline would be empty or
// wrong - the visual pass is recorded instead.
// =========================================================================

public sealed class BasicOps_AutomationDriver : ITestCase
{
    public string Name => "Automation Driver (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 170;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        // [VISUAL-PASS] 2026-12-06 no IR to diff; this case drives the automation driver create/find/destroy only and creates no asset, so the visual pass is recorded here instead of a VerifyIrSnapshot baseline

        StepOk(ctx, EditorCall(ctx, "automation_driver_create", new { }),
            "created", "automation_driver_create");

        StepOk(ctx, EditorCall(ctx, "automation_driver_find", new { locator = "path=<SLevelEditor>" }),
            "found", "automation_driver_find path=<SLevelEditor>");

        StepOk(ctx, EditorCall(ctx, "automation_driver_destroy", new { }),
            "destroyed", "automation_driver_destroy");

        await Task.CompletedTask;
    }
}
