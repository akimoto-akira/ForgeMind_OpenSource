// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 142 - UMG Patch Error Semantics (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - patch types and error semantics"
//             (Tasks/UE_5.0UMG/UMG-PatchTypesAndErrorSemantics.md), question 5's error-code table,
//             restricted to what the step channel can reach in a single Create pass.
//
// Verification chain (spec section 6, done before writing):
//   * Bridge refusals (ForgeMindBridgeClient_WidgetChildren.cpp): duplicate widget name
//     fails with WIDGET_ALREADY_EXISTS (:1780); a second child on a single-child panel
//     fails with PANEL_SLOT_CAPACITY_EXCEEDED (:1890); a missing parent or component
//     fails with WIDGET_NOT_FOUND (:1797, :1206); an unknown property fails with
//     PROPERTY_NOT_FOUND (:1225); a slot key foreign to the slot class fails with
//     PANEL_SLOT_MISMATCH (:370) and an out-of-range align with INVALID_SLOT_ALIGN
//     (:105, exercised on canvas by No. 134 question 5).
//   * The doc's error codes WIDGET_TYPE_MISMATCH, WIDGET_TREE_CYCLE,
//     WIDGET_COMPILATION_FAILED, MOVIESCENE_COMPILE_FAILED and
//     ANIMATION_REFERENCE_NOT_FOUND are patch-channel conclusions (they judge
//     apply_asset_ir mode=update payloads) - excluded per the user ruling of
//     2026-11-24 that no case tests Update. WIDGET_TREE_DEPTH_EXCEEDED is an
//     IR-layer warning (ForgeMindIR_UMG.cpp:342), not a step-channel refusal.
//
// Rulings applied (user, 2026-11-24):
//   * Update-subject questions (doc questions 1-4 and 6) are excluded entirely.
//   * The negative half lives on the step channel only: ApplyDsl fails on any bridge
//     refusal, so a DSL block cannot assert "rejected" (the same ruling No. 134
//     questions 5/7 recorded). Each refusal is asserted through the returned flag AND
//     the bridge's own error code, then the case proves the refusal changed nothing
//     by saving the untouched positive shape.
//   * Mis-touch comparison (VerifyIrSnapshot) was inserted here on the user's
//     instruction (spec section 9); it covers both the step-built and DSL assets.
// =========================================================================

public sealed class Umg_PatchErrorCodes : ITestCase
{
    public string Name => "UMG Patch Error Semantics (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 142;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_StepChannelRefusalCodes(ctx);

        await Task.CompletedTask;
    }

    private static void BuildQ1_StepChannelRefusalCodes(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Err1_A";

        // positive shape: canvas root, a box branch, a single-content SizeBox branch
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Err1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "VerticalBox", name = "VBox", parent = "Root",
        }), "added", "add_widget_child VerticalBox VBox");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "Body", parent = "VBox",
        }), "added", "add_widget_child TextBlock Body under VBox");
        SetWidgetText(ctx, a1, "Body", "UmgErr1", "Refusal board");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "Caption", parent = "Root",
        }), "added", "add_widget_child TextBlock Caption under Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "SizeBox", name = "Holder", parent = "Root",
        }), "added", "add_widget_child SizeBox Holder");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "Image", name = "Content0", parent = "Holder",
        }), "added", "add_widget_child Image Content0 under Holder");

        // WIDGET_NOT_FOUND: the component name resolves to nothing
        var missingWidget = EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "NoSuchWidget", property = "Text", value = "x",
        });
        ctx.AssertTrue(!GetBool(missingWidget, "set"),
            $"set_component_property on a widget that does not exist was accepted for {a1}: " +
            missingWidget.ToJsonString());
        ctx.AssertTrue(GetStr(missingWidget, "code") == "WIDGET_NOT_FOUND",
            $"expected WIDGET_NOT_FOUND, got '{GetStr(missingWidget, "code")}': " +
            missingWidget.ToJsonString());

        // PROPERTY_NOT_FOUND: the widget is real, the reflected property is not
        var missingProperty = EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Body", property = "NoSuchProperty", value = 1,
        });
        ctx.AssertTrue(!GetBool(missingProperty, "set"),
            $"set_component_property with an unknown property was accepted for {a1}: " +
            missingProperty.ToJsonString());
        ctx.AssertTrue(GetStr(missingProperty, "code") == "PROPERTY_NOT_FOUND",
            $"expected PROPERTY_NOT_FOUND, got '{GetStr(missingProperty, "code")}': " +
            missingProperty.ToJsonString());

        // PANEL_SLOT_MISMATCH: anchors is a CanvasPanelSlot attribute, the VerticalBoxSlot
        // of Body does not admit it (BoxSlotKeys / GridSlotKeys / PlainSlotKeys tables)
        var slotMismatch = EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1,
            widget = "Body",
            property = "anchors",
            value = new
            {
                min = new { x = 0.0, y = 0.0 },
                max = new { x = 1.0, y = 1.0 },
            },
        });
        ctx.AssertTrue(!GetBool(slotMismatch, "set"),
            $"anchors accepted on a VerticalBoxSlot for {a1}: {slotMismatch.ToJsonString()}");
        ctx.AssertTrue(GetStr(slotMismatch, "code") == "PANEL_SLOT_MISMATCH",
            $"expected PANEL_SLOT_MISMATCH, got '{GetStr(slotMismatch, "code")}': " +
            slotMismatch.ToJsonString());

        // INVALID_SLOT_ALIGN: 'TopLeft' is outside the six-value align set the bridge admits
        var badAlign = EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "Caption", property = "align", value = "TopLeft",
        });
        ctx.AssertTrue(!GetBool(badAlign, "set"),
            $"align=TopLeft was accepted for {a1}: {badAlign.ToJsonString()}");
        ctx.AssertTrue(GetStr(badAlign, "code") == "INVALID_SLOT_ALIGN",
            $"expected INVALID_SLOT_ALIGN, got '{GetStr(badAlign, "code")}': " +
            badAlign.ToJsonString());

        // WIDGET_ALREADY_EXISTS: the duplicate name is refused, the original keeps its content
        var duplicate = EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "Body", parent = "VBox",
        });
        ctx.AssertTrue(!GetBool(duplicate, "added"),
            $"a duplicate widget name was accepted for {a1}: {duplicate.ToJsonString()}");
        ctx.AssertTrue(GetStr(duplicate, "code") == "WIDGET_ALREADY_EXISTS",
            $"expected WIDGET_ALREADY_EXISTS, got '{GetStr(duplicate, "code")}': " +
            duplicate.ToJsonString());

        // PANEL_SLOT_CAPACITY_EXCEEDED: USizeBox holds a single child and already has one
        var capacity = EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "Image", name = "Second", parent = "Holder",
        });
        ctx.AssertTrue(!GetBool(capacity, "added"),
            $"a second child on a single-content SizeBox was accepted for {a1}: " +
            capacity.ToJsonString());
        ctx.AssertTrue(GetStr(capacity, "code") == "PANEL_SLOT_CAPACITY_EXCEEDED",
            $"expected PANEL_SLOT_CAPACITY_EXCEEDED, got '{GetStr(capacity, "code")}': " +
            capacity.ToJsonString());

        // every refusal above changed nothing: the positive shape compiles and saves as-is
        CompileAndSave(ctx, a1);

        var children = EditorCall(ctx, "list_widget_children", new { path = a1 });
        StepOk(ctx, children, "found", "list_widget_children Umg_Err1_A");
        ctx.AssertTrue(TryGetInt(children, "count", out var count) && count == 6,
            $"after six refusals the tree should still hold Root/VBox/Body/Caption/Holder/Content0 " +
            $"(6 widgets), got {count}: {children.ToJsonString()}");

        VerifyIrSnapshot(ctx, a1);

        // -- B-side: the same positive shape authored in one Create pass --
        const string b1 = "/Game/Tests/UE5_0/Umg_Err1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Err1_B");
        VerifyIrSnapshot(ctx, b1);
        VerifyIrSnapshot(ctx, a1, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "Body");
        ExpectSameWidgetIr(ctx, a1, b1, "Holder", slot: true);
    }
}
