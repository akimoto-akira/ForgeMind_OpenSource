// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 172 - Config Project Settings (UE 5.0)
//
// Reads and writes real editor/project config objects by className + propertyName
// on their CDO, then restores the original value after asserting.
// [VISUAL-PASS] 2026-12-06 no IR to diff; setting round-trip and restore checked via found/set flags
// =========================================================================

public sealed class BasicOps_ConfigProjectSettings : ITestCase
{
    public string Name => "Config Project Settings (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 172;
    public bool RequiresOrderFilter => true;
    private static void VerifySettingRoundTrip(
        TestContext ctx, string className, string propertyName, string testValue)
    {
        // Read the current value first so the original setting can be restored.
        var before = EditorCall(ctx, "config_get", new
        {
            className,
            propertyName,
        });
        StepOk(ctx, before, "found", $"config_get {className}.{propertyName}");
        string original = GetStr(before, "value");

        try
        {
            var written = EditorCall(ctx, "config_set", new
            {
                className,
                propertyName,
                value = testValue,
            });
            StepOk(ctx, written, "set", $"config_set {className}.{propertyName}={testValue}");

            var after = EditorCall(ctx, "config_get", new
            {
                className,
                propertyName,
            });
            StepOk(ctx, after, "found", $"config_get {className}.{propertyName} (read-back)");
            ctx.AssertTrue(GetStr(after, "value") == testValue,
                $"{className}.{propertyName}: expected '{testValue}', got '{GetStr(after, "value")}'");
        }
        finally
        {
            // Always restore, including when an assertion above throws.
            EditorCall(ctx, "config_set", new
            {
                className,
                propertyName,
                value = original,
            });
        }
    }

    public async Task Run(TestContext ctx)
    {
        // Editor setting: PIE sound preference (bool, no gameplay side effects).
        VerifySettingRoundTrip(ctx, "LevelEditorPlaySettings", "EnableGameSound", "False");

        // Project setting: packaging full rebuild flag (bool, config-backed).
        VerifySettingRoundTrip(ctx, "ProjectPackagingSettings", "FullRebuild", "True");

        await Task.CompletedTask;
    }
}
