// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 141 - UMG Asset Declaration And CRUD (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - asset declaration and CRUD"
//             (Tasks/UE_5.0UMG/UMG-AssetDeclarationAndCRUD.md)
//
// Verification chain (spec section 6, done before writing):
//   * Engine source (UE 5.0.3): UUserWidget is the widget blueprint parent
//     (Runtime/UMG/Public/Blueprint/UserWidget.h); UWidgetTree RootWidget /
//     FindWidget / ConstructWidget (WidgetTree.h).
//   * Bridge surface: create_blueprint resolves a user-defined parent through
//     ForgeMindResolveBlueprintClassByName (ForgeMindBridgeClient.cpp:2193),
//     so parentClass = "Umg_Crud3_Base" reaches the generated _C class;
//     list_widget_children answers {found, rootWidget, count, widgets[]}
//     (ForgeMindBridgeClient_WidgetChildren.cpp:2120).
//   * [Extends(typeof(X))] lowers to the asset path of the block named X in
//     the same payload (core grammar section 11.5), measured on the Blueprint
//     DSL since the Actor-based cases (Blueprint_Audio and friends).
//
// Rulings applied (user, 2026-11-24):
//   * The doc's question 2 (Mode = Update) and question 5 (Save = false plus a
//     second apply) are excluded: the standing rule is that a case does not
//     test Update without the user's exemption, and no exemption was granted.
//   * Question 4 (Mode = Delete / delete_asset) is excluded: Delete does not go
//     into a test case.
//   * Slot-argument ruling (A-side steps win, as in No. 133/139/140): the step
//     lists never write a slot field, so the DSL uses bare Slot() and the doc's
//     "align: Top" canvas fragments are not restated.
//   * FText is authored as the three-part object {namespace, key, source} on
//     both channels (a bare string is refused for an FText property).
//   * Mis-touch comparison (VerifyIrSnapshot) was inserted here on the user's
//     instruction (spec section 9); it covers both questions on both channels.
// =========================================================================

public sealed class Umg_CrudDeclaration : ITestCase
{
    public string Name => "UMG Asset Declaration And CRUD (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 141;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_CreateMinimalTree(ctx);
        BuildQ3_ExtendsDerivedWidget(ctx);

        await Task.CompletedTask;
    }

    // Q1: the smallest create - one canvas root, one text leaf.
    private static void BuildQ1_CreateMinimalTree(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Crud1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Crud1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "Title", parent = "Root",
        }), "added", "add_widget_child TextBlock Title under Root");
        SetWidgetText(ctx, a1, "Title", "UmgCrud1", "Main Menu");

        CompileAndSave(ctx, a1);

        // the readback steps the doc asks for: flat identity first, then the IR tree
        var children = EditorCall(ctx, "list_widget_children", new { path = a1 });
        StepOk(ctx, children, "found", "list_widget_children Umg_Crud1_A");
        ctx.AssertTrue(GetStr(children, "rootWidget") == "Root",
            $"list_widget_children Umg_Crud1_A: rootWidget should be Root, got '{GetStr(children, "rootWidget")}'");
        ctx.AssertTrue(TryGetInt(children, "count", out var count) && count == 2,
            $"list_widget_children Umg_Crud1_A: expected 2 widgets (Root + Title), got {count}");

        var ir = EditorCall(ctx, "get_asset_ir", new { path = a1 });
        StepOk(ctx, ir, "success", "get_asset_ir Umg_Crud1_A");
        string irText = ir.ToJsonString();
        ctx.AssertTrue(irText.Contains("\"Root\"", StringComparison.Ordinal),
            "get_asset_ir Umg_Crud1_A: widgetTree carries no Root entry");
        ctx.AssertTrue(irText.Contains("\"Title\"", StringComparison.Ordinal),
            "get_asset_ir Umg_Crud1_A: widgetTree carries no Title entry");

        VerifyIrSnapshot(ctx, a1);

        const string b1 = "/Game/Tests/UE5_0/Umg_Crud1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Crud1_B");
        VerifyIrSnapshot(ctx, b1);
        VerifyIrSnapshot(ctx, a1, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "Title");
    }

    // Q3: a derived widget blueprint whose parent is another widget blueprint.
    private static void BuildQ3_ExtendsDerivedWidget(TestContext ctx)
    {
        const string baseAsset = "/Game/Tests/UE5_0/Umg_Crud3_Base";

        // the parent asset first, on the step channel: an empty widget tree, compile + save
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = baseAsset, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Crud3_Base");
        CompileAndSave(ctx, baseAsset);

        const string a3 = "/Game/Tests/UE5_0/Umg_Crud3_A";
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "Umg_Crud3_Base",
        }), "created", "create_blueprint Umg_Crud3_A with parent Umg_Crud3_Base");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "TextBlock", name = "Title", parent = "Root",
        }), "added", "add_widget_child TextBlock Title under Root");
        SetWidgetText(ctx, a3, "Title", "UmgCrud3", "Derived Panel");

        CompileAndSave(ctx, a3);

        var ir = EditorCall(ctx, "get_asset_ir", new { path = a3 });
        StepOk(ctx, ir, "success", "get_asset_ir Umg_Crud3_A");
        string irText = ir.ToJsonString();
        ctx.AssertTrue(irText.Contains("Umg_Crud3_Base", StringComparison.Ordinal),
            "get_asset_ir Umg_Crud3_A: the IR does not name the derived parent Umg_Crud3_Base");

        VerifyIrSnapshot(ctx, a3);

        // the derived block alone: [Extends(typeof(Umg_Crud3_Base))] carries the bare
        // parent name (no alias is declared for it), and the bridge resolves that name to
        // the generated _C class of the base asset the A side just built and saved - the
        // same resolution ForgeMindBridgeClient.cpp:2193 performs for the step channel.
        // Restating the base block with Mode = Create would hit the clobber check, because
        // the step channel already owns that asset path.
        const string b3 = "/Game/Tests/UE5_0/Umg_Crud3_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Crud3_B");
        VerifyIrSnapshot(ctx, b3);
        VerifyIrSnapshot(ctx, a3, b3);
        ExpectSameWidgetIr(ctx, a3, b3, "Title");
    }
}
