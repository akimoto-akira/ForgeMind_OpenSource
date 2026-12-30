// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;
using static ForgeMindServer.Test.BlueprintTestHelper;

// =========================================================================
// No. 157 - Live Coding (UE 5.0)
//
// Calls the bridge "live_coding" compile action and checks the compiled flag.
// [VISUAL-PASS] 2026-12-04 no IR to diff; Live Coding compile checked via compiled flag
// =========================================================================

public sealed class BasicOps_LiveCoding : ITestCase
{
    public string Name => "Live Coding (UE 5.0)";
    public string Group => "UE5.0";
    public int Order => 157;
    public bool RequiresOrderFilter => true;
    public async Task Run(TestContext ctx)
    {
        StepOk(ctx, EditorCall(ctx, "live_coding", new
        {
            action = "compile",
        }), "compiled", "live_coding compile");

        await Task.CompletedTask;
    }
}
