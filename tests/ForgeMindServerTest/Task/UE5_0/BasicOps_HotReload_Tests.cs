// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;
using static ForgeMindServer.Test.BlueprintTestHelper;

// =========================================================================
// No. 156 - Hot Reload (UE 5.0)
//
// Calls the bridge "hot_reload" command to recompile and reload the
// ForgeMindForUE module itself, then waits for the asynchronous reload to finish.
// [VISUAL-PASS] 2026-12-03 no IR to diff; module hot reload checked via reloaded flag
// =========================================================================

public sealed class BasicOps_HotReload : ITestCase
{
    public string Name => "Hot Reload (UE 5.0)";
    public string Group => "UE5.0";
    public int Order => 156;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        StepOk(ctx, EditorCall(ctx, "hot_reload", new
        {
            module = "ForgeMindForUE",
        }), "reloaded", "hot_reload ForgeMindForUE");

        // The bridge schedules the reload on a later tick; wait for the module
        // DLL to finish recompiling and reloading before the case ends.
        
        await Task.Delay(TimeSpan.FromSeconds(100));
    }
}
