// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 147 - UMG Combined Scenes And Cross-Domain Batch (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - combined scenes and cross-domain
//             batch" (Tasks/UE_5.0UMG/UMG-CombinedScenesAndCrossDomainBatch.md), reduced per the
//             2026-11-24 rulings.
//
// Verification chain (spec section 6, done before writing):
//   * Widget property names carried over from the previously transcribed docs
//     (Image Brush, TextBlock Text/Font, ProgressBar Percent, Slider Value /
//     MinValue / MaxValue, ComboBoxString, BackgroundBlur BlurStrength) - all
//     verified there against the 5.0.3 source and the engine index.
//   * Batch surface (BatchIRAssembler.cs:111-139): one DSL payload with several
//     asset blocks assembles assets[] in block order; [Material] and
//     [WidgetBlueprint] blocks route to their own translators.
//   * Material DSL surface (MaterialTranslator.cs, per Material_ScalarParam No. 78):
//     [Parameter("Name", Float, Default = ..)] fields plus a bare "Name = Var;"
//     output assignment.
//   * Engine index: RemoveFromParent is a UUserWidget callable (SpkTool overloads
//     resolves it; owner UUserWidget).
//
// Rulings applied (user, 2026-11-24):
//   * Doc question 2 (UPDATE iteration of the same HUD) is excluded - Update does
//     not go into a case.
//   * Doc question 3's deliberately malformed nested block is excluded: ApplyDsl
//     throws on the refusal, so "rejected" cannot be asserted as a pass without a
//     try (spec section 6).
//   * Question 4's animation asset and TitleFadeIn reference are excluded (the
//     standalone animation asset ruling of No. 146); ESelectInfo::Type parameter
//     and ComboBoxString DefaultOptions / SelectedOption are left out (array-of-
//     shared-pointer conversion unverified); SetText inside [Function] bodies is
//     left out (setter-call lowering on FText unverified) - function bodies keep
//     the proven PrintString form of No. 138.
//   * Canvas aligns stay inside the legal six-value set (the doc's own ruling
//     against BottomLeft / BottomRight); the "Spacer or canvas offsets, both once"
//     step is kept on both channels.
//   * Texture references use StarterContent assets (user ruling): T_Concrete_Grime_D /
//     T_Brick_Cut_Stone_D / T_Metal_Gold_D.
//   * Mis-touch comparison (VerifyIrSnapshot) covers every asset of this case: the user
//     named this file, which is the confirmation spec section 9 asks for. The seeded
//     baselines under TestRuns/<version>/ are the visually confirmed reference - a mismatch
//     is reported, never resolved by deleting the baseline.
//   * HealthText.ColorAndOpacity fix (owner finding 2026-11-28): both text spellings -
//     bare "(R=..)" and "(SpecifiedColor=(R=..))" - reported set=true while leaving the
//     color unwritten (Details showed the CDO white after a save + editor restart; the
//     engine's struct ImportText returns non-null on an unmatched member, silently
//     skipping it). The A side now authors the structured object, the same JSON-object
//     conversion the Details panel drives (ApplyJsonValueToProperty -> JsonValueToUProperty,
//     the B side's channel all along), and both sides read the landed value back through
//     get_asset_ir (ExpectWidgetColor) so a silent no-write can no longer pass.
//   * Read-back shape for that check (same day): a panel hangs its children off
//     slots[].widget (IR rules section 2.2), so the widget is located through the shared
//     walker (FindWidgetNode) instead of the top-level array, and FSlateColor.SpecifiedColor
//     - a struct member that is itself a struct - arrives in the engine's text form because
//     the shared reader expands only the outermost struct level. The first run of this case
//     failed on both counts while the asset itself was correct (TestRuns 20261128_1902:
//     'HealthText' reported missing although the read-back carried it under Root/HealthRow,
//     SpecifiedColor R=1.0 G=0.2 as authored). ExpectWidgetColor accepts either spelling, so
//     neither defect can turn the check into a no-op.
// =========================================================================

public sealed class Umg_CombinedBatch : ITestCase
{
    public string Name => "UMG Combined Scenes And Cross-Domain Batch (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 147;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_HudOneScreen(ctx);
        BuildQ3_CrossDomainBatch(ctx);
        BuildQ4_RpgThreeScreens(ctx);

        await Task.CompletedTask;
    }

    // Q1: HUD with four regions, legal canvas aligns, a Spacer, and four handlers as events.
    private static void BuildQ1_HudOneScreen(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Hud1_A";

        // Start from zero: create_blueprint reuses an existing asset (its 'overwrite' field only
        // applies to levels), so the previous run's function graphs would survive and A would carry
        // both the old function graphs and the new events while B carries events only.
        EditorCall(ctx, "delete_asset", new { path = a1 });
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Hud1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        // crosshair, centered
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "Image", name = "Crosshair", parent = "Root",
        }), "added", "add_widget_child Image Crosshair");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Crosshair", property = "Brush",
            value = "(ResourceObject=/Game/StarterContent/Textures/T_Concrete_Grime_D,ImageSize=(X=32,Y=32))",
        }), "set", "set_component_property Crosshair Brush");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "Crosshair", property = "RenderTransform",
            value = "(Translation=(X=-16,Y=-16))",
        }), "set", "set_component_property Crosshair RenderTransform");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "Crosshair", property = "align", value = "Center",
        }), "set", "set_widget_slot_property Crosshair align=Center");

        // health row, bottom left side of the legal align set
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "HorizontalBox", name = "HealthRow", parent = "Root",
        }), "added", "add_widget_child HorizontalBox HealthRow");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "HealthRow", property = "align", value = "Bottom",
        }), "set", "set_widget_slot_property HealthRow align=Bottom");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "Image", name = "HeartIcon", parent = "HealthRow",
        }), "added", "add_widget_child Image HeartIcon");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "HeartIcon", property = "Brush",
            value = "(ResourceObject=/Game/StarterContent/Textures/T_Brick_Cut_Stone_D,ImageSize=(X=24,Y=24))",
        }), "set", "set_component_property HeartIcon Brush");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "HealthText", parent = "HealthRow",
        }), "added", "add_widget_child TextBlock HealthText");
        SetWidgetText(ctx, a1, "HealthText", "UmgHud1", "100");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "HealthText", property = "ColorAndOpacity",
            // UTextBlock::ColorAndOpacity is an FSlateColor (TextBlock.h:127). Authored as a
            // structured object, the same JSON-object conversion the Details panel drives
            // (ApplyJsonValueToProperty -> JsonValueToUProperty) - the textual ImportText form
            // reported set=true while leaving the color unwritten (owner finding 2026-11-28:
            // Details showed the CDO white after a save + editor restart, both spellings).
            value = new
            {
                specifiedColor = new { r = 1.0, g = 0.2, b = 0.2, a = 1.0 },
            },
        }), "set", "set_component_property HealthText ColorAndOpacity structured");
        // read back what actually landed in the template - the two channels must carry the
        // same SpecifiedColor, not just a set=true
        ExpectWidgetColor(ctx, a1, "HealthText", "colorAndOpacity", "specifiedColor", 1.0, 0.2);

        // ammo row
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "HorizontalBox", name = "AmmoRow", parent = "Root",
        }), "added", "add_widget_child HorizontalBox AmmoRow");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "AmmoRow", property = "align", value = "Bottom",
        }), "set", "set_widget_slot_property AmmoRow align=Bottom");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "Image", name = "AmmoIcon", parent = "AmmoRow",
        }), "added", "add_widget_child Image AmmoIcon");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "AmmoIcon", property = "Brush",
            value = "(ResourceObject=/Game/StarterContent/Textures/T_Metal_Gold_D,ImageSize=(X=20,Y=20))",
        }), "set", "set_component_property AmmoIcon Brush");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "AmmoCountText", parent = "AmmoRow",
        }), "added", "add_widget_child TextBlock AmmoCountText");
        SetWidgetText(ctx, a1, "AmmoCountText", "UmgHud1", "30");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "AmmoMaxText", parent = "AmmoRow",
        }), "added", "add_widget_child TextBlock AmmoMaxText");
        SetWidgetText(ctx, a1, "AmmoMaxText", "UmgHud1", "/ 90");

        // interaction prompt: collapsed, lifted by canvas offsets (the doc's padding half)
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "TextBlock", name = "InteractionPrompt", parent = "Root",
        }), "added", "add_widget_child TextBlock InteractionPrompt");
        SetWidgetText(ctx, a1, "InteractionPrompt", "UmgHud1", "Press E to interact");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "InteractionPrompt", property = "Visibility",
            value = "Collapsed",
        }), "set", "set_component_property InteractionPrompt Visibility=Collapsed");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "InteractionPrompt", property = "align", value = "Bottom",
        }), "set", "set_widget_slot_property InteractionPrompt align=Bottom");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "InteractionPrompt", property = "offsets",
            value = new { left = 0.0, top = 0.0, right = 0.0, bottom = 120.0 },
        }), "set", "set_widget_slot_property InteractionPrompt offsets=(0,0,0,120)");

        // and the Spacer half: the same lift expressed by a real widget
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "Spacer", name = "BottomGap", parent = "Root",
        }), "added", "add_widget_child Spacer BottomGap");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a1, component = "BottomGap", property = "Size",
            value = new { x = 0.0, y = 120.0 },
        }), "set", "set_component_property BottomGap Size=(0,120)");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a1, widget = "BottomGap", property = "align", value = "Bottom",
        }), "set", "set_widget_slot_property BottomGap align=Bottom");

        // The four handlers carry no return value and no out parameter, so the DSL channel builds
        // them as EVENTS, not function graphs (graph kind is decided by signature). Author the same
        // shape on the step channel: a CustomEvent in EventGraph with its body hanging off the then
        // pin - one asset described by both channels, not a function list on one side and an event
        // graph on the other.
        string[] handlers = ["UpdateHealth", "UpdateAmmo", "ShowInteractionPrompt", "HideInteractionPrompt"];
        // Two passes, in the order the DSL channel builds them: every entry node first, then every
        // body. Interleaving the two would leave the same nodes in a different sequence, and a
        // position-wise cross-channel comparison then reads them as different assets.
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string handler in handlers)
        {
            var ev = EditorCall(ctx, "add_blueprint_node", new
            {
                path = a1, kind = "customevent", name = handler,
            });
            ctx.AssertTrue(GetBool(ev, "added"),
                $"add_blueprint_node customevent {handler} on {a1}: {ev.ToJsonString()}");
            entries[handler] = GetStr(ev, "nodeId");
        }
        foreach (string handler in handlers)
        {
            var print = AddNode(ctx, a1, "EventGraph", "PrintString", 300, 0, "KismetSystemLibrary");
            SetPinDefault(ctx, a1, print.nodeId, "InString", "hud:" + handler);
            Connect(ctx, a1, entries[handler], "then", print.nodeId, "execute");
        }

        CompileAndSave(ctx, a1);

        // The body check moves with the shape: an event's body hangs off the entry's then pin, so
        // the old "return node is fed" probe would ask for a FunctionResult that no longer exists.
        var functionGraphs = FunctionGraphNames(ctx, a1);
        ctx.AssertTrue(functionGraphs.Count == 0,
            $"{a1}: the four handlers have no return value and no out parameter, so they must be " +
            $"events, not function graphs; function list is [{string.Join(",", functionGraphs)}]");
        foreach (string handler in handlers)
        {
            ExpectEventHandlerBody(ctx, a1, handler);
        }

        var children = EditorCall(ctx, "list_widget_children", new { path = a1 });
        StepOk(ctx, children, "found", "list_widget_children Umg_Hud1_A");
        ctx.AssertTrue(TryGetInt(children, "count", out var count) && count == 11,
            $"list_widget_children Umg_Hud1_A: expected 11 widgets, got {count}");


        // -- B-side: one Create pass, aligns inside the legal set, same Spacer --
        const string b1 = "/Game/Tests/UE5_0/Umg_Hud1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Hud1_B");
        ExpectWidgetColor(ctx, a1, "HealthText", "colorAndOpacity", "specifiedColor", 1.0, 0.2);
        ExpectWidgetColor(ctx, b1, "HealthText", "colorAndOpacity", "specifiedColor", 1.0, 0.2);
        ExpectSameWidgetIr(ctx, a1, b1, "Crosshair");
        ExpectSameWidgetIr(ctx, a1, b1, "InteractionPrompt", slot: true);
        ExpectSameWidgetIr(ctx, a1, b1, "BottomGap");

        // Mis-touch comparison (spec section 9): both assets of this scene against their
        // baselines, so a later fix elsewhere that silently reshapes this scene is caught.
        VerifyIrSnapshot(ctx, a1);
        VerifyIrSnapshot(ctx, b1);
    }

    // Q3: one DSL payload, three blocks across two domains, block order kept;
    // the widget references the material built earlier in the same payload.
    private static void BuildQ3_CrossDomainBatch(TestContext ctx)
    {
        // -- A-side: the same three assets, step by step --
        const string aMat = "/Game/Tests/UE5_0/M_BarFill_A";
        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = aMat, domain = "UI", blendMode = "Opaque",
        }), "created", "create_material M_BarFill_A");
        string paramId = ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = aMat,
            expressionClass = "MaterialExpressionScalarParameter",
            name = "FillAmount",
            defaultValue = 0.8,
        }), "add MaterialExpressionScalarParameter(FillAmount)");
        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = aMat,
            fromExpression = paramId,
            fromPin = "",
            toExpression = "Material",
            toPin = "EmissiveColor",
        }), "connected", "connect FillAmount -> Material.EmissiveColor");
        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = aMat }),
            "compiled", "compile_material M_BarFill_A");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = aMat }),
            "saved", "save_asset M_BarFill_A");

        const string aEntry = "/Game/Tests/UE5_0/Umg_BarEntry_A";
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = aEntry, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_BarEntry_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aEntry, @class = "Border", name = "EntryRoot",
        }), "added", "add_widget_child Border EntryRoot");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aEntry, @class = "Image", name = "EntryFill", parent = "EntryRoot",
        }), "added", "add_widget_child Image EntryFill");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = aEntry, component = "EntryFill", property = "Brush",
            value = "(ResourceObject=/Game/Tests/UE5_0/M_BarFill_A)",
        }), "set", "set_component_property EntryFill Brush -> material");
        CompileAndSave(ctx, aEntry);

        const string aBatch = "/Game/Tests/UE5_0/Umg_Batch1_A";
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = aBatch, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Batch1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aBatch, @class = "Border", name = "BarBackground",
        }), "added", "add_widget_child Border BarBackground");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = aBatch, component = "BarBackground", property = "BrushColor",
            value = "(R=0.1,G=0.1,B=0.1,A=0.7)",
        }), "set", "set_component_property BarBackground BrushColor");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aBatch, @class = "Overlay", name = "BarStack", parent = "BarBackground",
        }), "added", "add_widget_child Overlay BarStack under Border");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aBatch, @class = "ProgressBar", name = "HealthFill", parent = "BarStack",
        }), "added", "add_widget_child ProgressBar HealthFill");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = aBatch, component = "HealthFill", property = "Percent", value = 1.0,
        }), "set", "set_component_property HealthFill Percent=1.0");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aBatch, @class = "TextBlock", name = "HealthLabel", parent = "BarStack",
        }), "added", "add_widget_child TextBlock HealthLabel");
        SetWidgetText(ctx, aBatch, "HealthLabel", "UmgBatch1", "DESTRUCTIBLE");
        CompileAndSave(ctx, aBatch);


        // -- B-side: ONE payload, three blocks, material first (dependency order) --
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = "/Game/Tests/UE5_0/M_BarFill_B" }),
            "saved", "save_asset M_BarFill_B");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = "/Game/Tests/UE5_0/Umg_BarEntry_B" }),
            "saved", "save_asset Umg_BarEntry_B");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = "/Game/Tests/UE5_0/Umg_Batch1_B" }),
            "saved", "save_asset Umg_Batch1_B");

        // all three landed, in block order, and the cross-domain reference resolves
        var materialIr = EditorCall(ctx, "get_asset_ir", new { path = "/Game/Tests/UE5_0/M_BarFill_B" });
        StepOk(ctx, materialIr, "success", "get_asset_ir M_BarFill_B (batch member)");
        ExpectSameWidgetIr(ctx, aEntry, "/Game/Tests/UE5_0/Umg_BarEntry_B", "EntryFill",
            pairedReferences: new[] { (A: aMat, B: "/Game/Tests/UE5_0/M_BarFill_B") });
        ExpectSameWidgetIr(ctx, aBatch, "/Game/Tests/UE5_0/Umg_Batch1_B", "HealthFill");

        // Mis-touch comparison (spec section 9): the three A assets and the three B assets the
        // one payload created, material included.
        VerifyIrSnapshot(ctx, aMat);
        VerifyIrSnapshot(ctx, "/Game/Tests/UE5_0/M_BarFill_B");
        VerifyIrSnapshot(ctx, aEntry);
        VerifyIrSnapshot(ctx, "/Game/Tests/UE5_0/Umg_BarEntry_B");
        VerifyIrSnapshot(ctx, aBatch);
        VerifyIrSnapshot(ctx, "/Game/Tests/UE5_0/Umg_Batch1_B");
    }

    // Q4: three RPG screens - main menu, dialogue, settings - with handler graphs.
    private static void BuildQ4_RpgThreeScreens(TestContext ctx)
    {
        // -- main menu --
        const string aMenu = "/Game/Tests/UE5_0/Umg_RpgMenu_A";
        // Start from zero, the way B's Mode = Create does: create_blueprint reuses an existing
        // asset, so the previous run's function graphs would else stay behind and A would describe
        // a different asset than B.
        EditorCall(ctx, "delete_asset", new { path = aMenu });
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = aMenu, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_RpgMenu_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aMenu, @class = "BackgroundBlur", name = "Root",
        }), "added", "add_widget_child BackgroundBlur Root");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = aMenu, component = "Root", property = "BlurStrength", value = 12.0,
        }), "set", "set_component_property Root BlurStrength=12");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aMenu, @class = "VerticalBox", name = "MainColumn", parent = "Root",
        }), "added", "add_widget_child VerticalBox MainColumn");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aMenu, @class = "TextBlock", name = "GameTitle", parent = "MainColumn",
        }), "added", "add_widget_child TextBlock GameTitle");
        SetWidgetText(ctx, aMenu, "GameTitle", "UmgRpgMenu", "REALM OF SHADOWS");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = aMenu, component = "GameTitle", property = "Font", value = "(Size=64)",
        }), "set", "set_component_property GameTitle Font=(Size=64)");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aMenu, @class = "VerticalBox", name = "ButtonColumn", parent = "MainColumn",
        }), "added", "add_widget_child VerticalBox ButtonColumn");
        (string Btn, string Text, string Handler)[] buttons =
        [
            ("NewGameBtn", "New Game", "OnNewGame"),
            ("LoadGameBtn", "Load Game", "OnLoadGame"),
            ("SettingsBtn", "Settings", "OnSettings"),
            ("QuitBtn", "Quit", "OnQuit"),
        ];
        foreach ((string btn, string text, _) in buttons)
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = aMenu, @class = "Button", name = btn, parent = "ButtonColumn",
            }), "added", $"add_widget_child Button {btn}");
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = aMenu, @class = "TextBlock", name = $"{btn}Text", parent = btn,
            }), "added", $"add_widget_child TextBlock {btn}Text");
            SetWidgetText(ctx, aMenu, $"{btn}Text", "UmgRpgMenu", text);
        }
        // Same shape B's DSL builds: each handler carries no return value and no out parameter, so it
        // is an EVENT; each Button binds OnClicked to it; and the bound event's then pin calls the
        // handler - `OnClicked += OnNewGame` lowers to a ComponentBoundEvent PLUS a call node, not to
        // a designer-side binding table entry. Entries first, then bodies, then the pairs, so the node
        // sequence is B's sequence and a position-wise comparison reads one asset, not two.
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((_, _, string handler) in buttons)
        {
            var ev = EditorCall(ctx, "add_blueprint_node", new
            {
                path = aMenu, kind = "customevent", name = handler,
            });
            ctx.AssertTrue(GetBool(ev, "added"),
                $"add_blueprint_node customevent {handler} on {aMenu}: {ev.ToJsonString()}");
            entries[handler] = GetStr(ev, "nodeId");
        }
        foreach ((_, _, string handler) in buttons)
        {
            var print = AddNode(ctx, aMenu, "EventGraph", "PrintString", 300, 0, "KismetSystemLibrary");
            SetPinDefault(ctx, aMenu, print.nodeId, "InString", "menu:" + handler);
            Connect(ctx, aMenu, entries[handler], "then", print.nodeId, "execute");
        }
        foreach ((string btn, _, string handler) in buttons)
        {
            var bound = EditorCall(ctx, "add_blueprint_node", new
            {
                path = aMenu, kind = "componentBoundEvent", component = btn, function = "OnClicked",
            });
            ctx.AssertTrue(GetBool(bound, "added"),
                $"add_blueprint_node componentBoundEvent {btn}.OnClicked on {aMenu}: {bound.ToJsonString()}");
            var call = EditorCall(ctx, "add_blueprint_node", new
            {
                path = aMenu, kind = "function", name = handler,
            });
            ctx.AssertTrue(GetBool(call, "added"),
                $"add_blueprint_node function {handler} on {aMenu}: {call.ToJsonString()}");
            Connect(ctx, aMenu, GetStr(bound, "nodeId"), "then", GetStr(call, "nodeId"), "execute");
        }
        CompileAndSave(ctx, aMenu);

        var menuFunctionGraphs = FunctionGraphNames(ctx, aMenu);
        ctx.AssertTrue(menuFunctionGraphs.Count == 0,
            $"{aMenu}: every handler has no return value and no out parameter, so none may be a " +
            $"function graph; function list is [{string.Join(",", menuFunctionGraphs)}]");
        foreach ((string btn, _, string handler) in buttons)
        {
            ExpectEventHandlerBody(ctx, aMenu, handler);
        }
        string menuGraph = ListWidgetGraph(ctx, aMenu, "EventGraph").ToJsonString();
        int boundCount = System.Text.RegularExpressions.Regex.Matches(menuGraph, "K2Node_ComponentBoundEvent").Count;
        ctx.AssertTrue(boundCount == 4,
            $"{aMenu}: four buttons bind OnClicked in B, but the event graph holds {boundCount} " +
            $"ComponentBoundEvent node(s). Graph reads: {menuGraph}");

        // -- dialogue --
        const string aDialog = "/Game/Tests/UE5_0/Umg_RpgDialog_A";
        // Start from zero, the way B's Mode = Create does, so no function graph from a previous run
        // survives to make A describe a different asset than B.
        EditorCall(ctx, "delete_asset", new { path = aDialog });
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = aDialog, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_RpgDialog_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aDialog, @class = "Border", name = "DialogueBox",
        }), "added", "add_widget_child Border DialogueBox");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = aDialog, component = "DialogueBox", property = "BrushColor",
            value = "(R=0.05,G=0.05,B=0.15,A=0.92)",
        }), "set", "set_component_property DialogueBox BrushColor");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aDialog, @class = "VerticalBox", name = "DialogColumn", parent = "DialogueBox",
        }), "added", "add_widget_child VerticalBox DialogColumn");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aDialog, @class = "TextBlock", name = "SpeakerName", parent = "DialogColumn",
        }), "added", "add_widget_child TextBlock SpeakerName");
        SetWidgetText(ctx, aDialog, "SpeakerName", "UmgRpgDialog", "Elder Mordak");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aDialog, @class = "RichTextBlock", name = "DialogueText", parent = "DialogColumn",
        }), "added", "add_widget_child RichTextBlock DialogueText");
        SetWidgetText(ctx, aDialog, "DialogueText", "UmgRpgDialog",
            "<Speech>Ah, traveler. The shadow grows...</Speech>");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aDialog, @class = "HorizontalBox", name = "ContinueRow", parent = "DialogColumn",
        }), "added", "add_widget_child HorizontalBox ContinueRow");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aDialog, @class = "Button", name = "ContinueBtn", parent = "ContinueRow",
        }), "added", "add_widget_child Button ContinueBtn");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aDialog, @class = "TextBlock", name = "ContinueText", parent = "ContinueBtn",
        }), "added", "add_widget_child TextBlock ContinueText");
        SetWidgetText(ctx, aDialog, "ContinueText", "UmgRpgDialog", "Continue");
        // B binds ContinueBtn.OnClicked to OnContinue, and OnContinue has no return value and no out
        // parameter, so it is an EVENT there: CustomEvent, body on the then pin, plus the
        // ComponentBoundEvent + call pair the DSL's `OnClicked += OnContinue` lowers to.
        var dialogEvent = EditorCall(ctx, "add_blueprint_node", new
        {
            path = aDialog, kind = "customevent", name = "OnContinue",
        });
        ctx.AssertTrue(GetBool(dialogEvent, "added"),
            $"add_blueprint_node customevent OnContinue on {aDialog}: {dialogEvent.ToJsonString()}");
        var dialogPrint = AddNode(ctx, aDialog, "EventGraph", "PrintString", 300, 0, "KismetSystemLibrary");
        SetPinDefault(ctx, aDialog, dialogPrint.nodeId, "InString", "dialog:OnContinue");
        Connect(ctx, aDialog, GetStr(dialogEvent, "nodeId"), "then", dialogPrint.nodeId, "execute");
        var dialogBound = EditorCall(ctx, "add_blueprint_node", new
        {
            path = aDialog, kind = "componentBoundEvent", component = "ContinueBtn", function = "OnClicked",
        });
        ctx.AssertTrue(GetBool(dialogBound, "added"),
            $"add_blueprint_node componentBoundEvent ContinueBtn.OnClicked on {aDialog}: " +
            dialogBound.ToJsonString());
        var dialogCall = EditorCall(ctx, "add_blueprint_node", new
        {
            path = aDialog, kind = "function", name = "OnContinue",
        });
        ctx.AssertTrue(GetBool(dialogCall, "added"),
            $"add_blueprint_node function OnContinue on {aDialog}: {dialogCall.ToJsonString()}");
        Connect(ctx, aDialog, GetStr(dialogBound, "nodeId"), "then", GetStr(dialogCall, "nodeId"), "execute");
        CompileAndSave(ctx, aDialog);

        var dialogFunctionGraphs = FunctionGraphNames(ctx, aDialog);
        ctx.AssertTrue(dialogFunctionGraphs.Count == 0,
            $"{aDialog}: OnContinue has no return value and no out parameter, so it must not be a " +
            $"function graph; function list is [{string.Join(",", dialogFunctionGraphs)}]");
        ExpectEventHandlerBody(ctx, aDialog, "OnContinue");
        string dialogGraph = ListWidgetGraph(ctx, aDialog, "EventGraph").ToJsonString();
        ctx.AssertTrue(dialogGraph.Contains("K2Node_ComponentBoundEvent", StringComparison.Ordinal),
            $"{aDialog}: B binds ContinueBtn.OnClicked to OnContinue, but the event graph holds no " +
            $"ComponentBoundEvent node. Graph reads: {dialogGraph}");

        // -- settings --
        const string aSettings = "/Game/Tests/UE5_0/Umg_RpgSettings_A";
        // Start from zero, the way B's Mode = Create does: a previous run's function graphs (OnClose
        // carried one) would else stay behind and A would describe a different asset than B.
        EditorCall(ctx, "delete_asset", new { path = aSettings });
        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = aSettings, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_RpgSettings_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "BackgroundBlur", name = "Root",
        }), "added", "add_widget_child BackgroundBlur Root");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = aSettings, component = "Root", property = "BlurStrength", value = 8.0,
        }), "set", "set_component_property Root BlurStrength=8");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "VerticalBox", name = "SettingsColumn", parent = "Root",
        }), "added", "add_widget_child VerticalBox SettingsColumn");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "TextBlock", name = "SettingsTitle", parent = "SettingsColumn",
        }), "added", "add_widget_child TextBlock SettingsTitle");
        SetWidgetText(ctx, aSettings, "SettingsTitle", "UmgRpgSettings", "SETTINGS");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "HorizontalBox", name = "VolumeRow", parent = "SettingsColumn",
        }), "added", "add_widget_child HorizontalBox VolumeRow");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "TextBlock", name = "VolumeLabel", parent = "VolumeRow",
        }), "added", "add_widget_child TextBlock VolumeLabel");
        SetWidgetText(ctx, aSettings, "VolumeLabel", "UmgRpgSettings", "Volume");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "Slider", name = "VolumeSlider", parent = "VolumeRow",
        }), "added", "add_widget_child Slider VolumeSlider");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = aSettings, component = "VolumeSlider", property = "Value", value = 0.8,
        }), "set", "set_component_property VolumeSlider Value=0.8");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "HorizontalBox", name = "QualityRow", parent = "SettingsColumn",
        }), "added", "add_widget_child HorizontalBox QualityRow");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "TextBlock", name = "QualityLabel", parent = "QualityRow",
        }), "added", "add_widget_child TextBlock QualityLabel");
        SetWidgetText(ctx, aSettings, "QualityLabel", "UmgRpgSettings", "Quality");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "ComboBoxString", name = "QualityCombo", parent = "QualityRow",
        }), "added", "add_widget_child ComboBoxString QualityCombo");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "Button", name = "CloseBtn", parent = "SettingsColumn",
        }), "added", "add_widget_child Button CloseBtn");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = aSettings, @class = "TextBlock", name = "CloseText", parent = "CloseBtn",
        }), "added", "add_widget_child TextBlock CloseText");
        SetWidgetText(ctx, aSettings, "CloseText", "UmgRpgSettings", "Close");
        // B declares three handlers, binds CloseBtn.OnClicked to OnClose only, and none of the three
        // has a return value or an out parameter - so all three are EVENTS there. Author the same
        // shape: entries first, then bodies (OnClose's body is PrintString -> RemoveFromParent), then
        // the ComponentBoundEvent + call pair the DSL's `OnClicked += OnClose` lowers to.
        string[] settingsHandlers = ["OnVolumeChanged", "OnQualityChanged", "OnClose"];
        var settingsEntries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string handler in settingsHandlers)
        {
            var ev = EditorCall(ctx, "add_blueprint_node", new
            {
                path = aSettings, kind = "customevent", name = handler,
            });
            ctx.AssertTrue(GetBool(ev, "added"),
                $"add_blueprint_node customevent {handler} on {aSettings}: {ev.ToJsonString()}");
            settingsEntries[handler] = GetStr(ev, "nodeId");
        }
        foreach (string handler in settingsHandlers)
        {
            var print = AddNode(ctx, aSettings, "EventGraph", "PrintString", 300, 0, "KismetSystemLibrary");
            SetPinDefault(ctx, aSettings, print.nodeId, "InString", "settings:" + handler);
            Connect(ctx, aSettings, settingsEntries[handler], "then", print.nodeId, "execute");
            if (handler == "OnClose")
            {
                var removeFromParent = AddNode(ctx, aSettings, "EventGraph", "RemoveFromParent",
                    450, 0, "UserWidget");
                Connect(ctx, aSettings, print.nodeId, "then", removeFromParent.nodeId, "execute");
            }
        }
        var settingsBound = EditorCall(ctx, "add_blueprint_node", new
        {
            path = aSettings, kind = "componentBoundEvent", component = "CloseBtn", function = "OnClicked",
        });
        ctx.AssertTrue(GetBool(settingsBound, "added"),
            $"add_blueprint_node componentBoundEvent CloseBtn.OnClicked on {aSettings}: " +
            settingsBound.ToJsonString());
        var settingsCall = EditorCall(ctx, "add_blueprint_node", new
        {
            path = aSettings, kind = "function", name = "OnClose",
        });
        ctx.AssertTrue(GetBool(settingsCall, "added"),
            $"add_blueprint_node function OnClose on {aSettings}: {settingsCall.ToJsonString()}");
        Connect(ctx, aSettings, GetStr(settingsBound, "nodeId"), "then", GetStr(settingsCall, "nodeId"), "execute");
        CompileAndSave(ctx, aSettings);

        var settingsFunctionGraphs = FunctionGraphNames(ctx, aSettings);
        ctx.AssertTrue(settingsFunctionGraphs.Count == 0,
            $"{aSettings}: none of the three handlers has a return value or an out parameter, so none " +
            $"may be a function graph; function list is [{string.Join(",", settingsFunctionGraphs)}]");
        foreach (string handler in settingsHandlers)
        {
            ExpectEventHandlerBody(ctx, aSettings, handler);
        }
        string settingsGraph = ListWidgetGraph(ctx, aSettings, "EventGraph").ToJsonString();
        ctx.AssertTrue(settingsGraph.Contains("K2Node_ComponentBoundEvent", StringComparison.Ordinal),
            $"{aSettings}: B binds CloseBtn.OnClicked to OnClose, but the event graph holds no " +
            $"ComponentBoundEvent node. Graph reads: {settingsGraph}");

        // -- B-side: three blocks in one payload, `+=` bindings in the initializers --
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = "/Game/Tests/UE5_0/Umg_RpgMenu_B" }),
            "saved", "save_asset Umg_RpgMenu_B");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = "/Game/Tests/UE5_0/Umg_RpgDialog_B" }),
            "saved", "save_asset Umg_RpgDialog_B");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = "/Game/Tests/UE5_0/Umg_RpgSettings_B" }),
            "saved", "save_asset Umg_RpgSettings_B");
        ExpectSameWidgetIr(ctx, aMenu, "/Game/Tests/UE5_0/Umg_RpgMenu_B", "NewGameBtn");
        ExpectSameWidgetIr(ctx, aDialog, "/Game/Tests/UE5_0/Umg_RpgDialog_B", "ContinueBtn");
        ExpectSameWidgetIr(ctx, aSettings, "/Game/Tests/UE5_0/Umg_RpgSettings_B", "CloseBtn");

        // Mis-touch comparison (spec section 9): three screens, six assets, both channels.
        VerifyIrSnapshot(ctx, aMenu);
        VerifyIrSnapshot(ctx, "/Game/Tests/UE5_0/Umg_RpgMenu_B");
        VerifyIrSnapshot(ctx, aDialog);
        VerifyIrSnapshot(ctx, "/Game/Tests/UE5_0/Umg_RpgDialog_B");
        VerifyIrSnapshot(ctx, aSettings);
        VerifyIrSnapshot(ctx, "/Game/Tests/UE5_0/Umg_RpgSettings_B");
    }

    // =====================================================================
    // local helpers (the shape cases 138 / 146 use)
    // =====================================================================

    // Reads one widget's color property back and asserts two of its components.
    //
    // The widget is looked up through the shared walker rather than by scanning widgetTree's top
    // level: a panel hangs its children off slots[].widget (IR rules section 2.2), so a widget two
    // levels down - HealthText inside Root / HealthRow - is absent from the top-level array, and a
    // flat scan reported it as "missing" while the read-back carried it correctly.
    //
    // The component shape itself is read tolerantly. A struct member that is itself a struct
    // (FSlateColor.SpecifiedColor) comes back in the engine's text form - the shared reader expands
    // only the outermost struct level (ForgeMindIR::GetProperty, ForgeMindIRCommon.cpp) - while a
    // member the reader does expand arrives as a {r,g,b,a} object. Both spellings are accepted so a
    // change on the read side cannot quietly turn this assertion into a no-op.
    private static void ExpectWidgetColor(TestContext ctx, string assetPath, string widgetName,
        string propertyName, string memberName, double expectedR, double expectedG)
    {
        var widget = FindWidgetNode(ReadWidgetTree(ctx, assetPath), widgetName);
        ctx.AssertTrue(widget is not null,
            $"get_asset_ir {assetPath}: widget '{widgetName}' missing from the read-back tree");
        JsonNode? property = FindMember(widget!, propertyName);
        ctx.AssertTrue(property is not null,
            $"get_asset_ir {assetPath} {widgetName}: property '{propertyName}' missing from the read-back: {widget!.ToJsonString()}");
        JsonNode? member = property is JsonObject propertyObject ? FindMember(propertyObject, memberName) : null;
        ctx.AssertTrue(member is not null,
            $"get_asset_ir {assetPath} {widgetName} {propertyName}: member '{memberName}' missing: {property!.ToJsonString()}");

        string where = $"get_asset_ir {assetPath} {widgetName}.{propertyName}.{memberName}";
        double actualR = ReadColorComponent(ctx, where, member!, "R");
        double actualG = ReadColorComponent(ctx, where, member!, "G");
        ctx.AssertTrue(System.Math.Abs(actualR - expectedR) < 0.01,
            $"{where}.R: expected {expectedR}, got {actualR}");
        ctx.AssertTrue(System.Math.Abs(actualG - expectedG) < 0.01,
            $"{where}.G: expected {expectedG}, got {actualG}");
    }

    /// <summary>One member of an IR object, matched case-insensitively (the write channel and the read side disagree on capitalisation).</summary>
    private static JsonNode? FindMember(JsonObject obj, string name)
    {
        foreach (var (key, value) in obj)
        {
            if (key.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }
        return null;
    }

    /// <summary>
    /// One component of a color member: either a number in a {r,g,b,a} object or a field of the
    /// engine's parenthesised text form "(R=1.000000,G=0.200000,B=0.200000,A=1.000000)".
    /// </summary>
    private static double ReadColorComponent(TestContext ctx, string where, JsonNode member, string component)
    {
        if (member is JsonObject obj)
        {
            JsonNode? value = FindMember(obj, component);
            ctx.AssertTrue(value is not null,
                $"{where}: component '{component}' missing: {obj.ToJsonString()}");
            return value!.GetValue<double>();
        }
        if (member.GetValueKind() == JsonValueKind.String)
        {
            string text = member.GetValue<string>();
            foreach (string field in text.Trim('(', ')').Split(','))
            {
                int split = field.IndexOf('=');
                if (split <= 0)
                {
                    continue;
                }
                if (field[..split].Trim().Equals(component, StringComparison.OrdinalIgnoreCase))
                {
                    return double.Parse(field[(split + 1)..].Trim(), CultureInfo.InvariantCulture);
                }
            }
        }
        ctx.AssertTrue(false,
            $"{where}: component '{component}' not readable from {member.ToJsonString()}");
        return double.NaN;
    }

    private static (string EntryId, string ResultId) CreateWidgetFunction(TestContext ctx,
        string assetPath, string funcName)
    {
        var created = EditorCall(ctx, "create_function_graph", new
        {
            path = assetPath,
            name = funcName,
        });
        ctx.AssertTrue(GetBool(created, "created"),
            $"create_function_graph {funcName} on {assetPath}: {GetStr(created, "reason")}");

        string entryId = "", resultId = "";
        foreach (var node in ListWidgetGraph(ctx, assetPath, funcName))
        {
            string cls = node?["class"]?.GetValue<string>() ?? "";
            if (cls.Contains("FunctionEntry", StringComparison.Ordinal))
            {
                entryId = node["id"]?.GetValue<string>() ?? "";
            }
            else if (cls.Contains("FunctionResult", StringComparison.Ordinal))
            {
                resultId = node["id"]?.GetValue<string>() ?? "";
            }
        }
        ctx.AssertTrue(entryId != "" && resultId != "",
            $"create_function_graph {funcName} on {assetPath}: entry/result nodes not found");
        return (entryId, resultId);
    }

    /// <summary>
    /// Names of the asset's FUNCTION graphs (definition.graphs entries whose kind is not "event").
    /// A handler carried by an event contributes nothing here, which is how the check proves the
    /// four handlers stopped being function graphs.
    /// </summary>
    private static HashSet<string> FunctionGraphNames(TestContext ctx, string assetPath)
    {
        var ir = EditorCall(ctx, "get_asset_ir", new { path = assetPath });
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var graph in ir?["response"]?["definition"]?["graphs"]?.AsArray() ?? new JsonArray())
        {
            string name = graph?["name"]?.GetValue<string>() ?? "";
            string kind = graph?["kind"]?.GetValue<string>() ?? "";
            if (name.Length > 0 && kind != "event")
                names.Add(name);
        }
        return names;
    }

    /// <summary>
    /// Asserts that an event-carried body exists: an event node named <paramref name="eventName"/>
    /// sits in EventGraph and something is wired off its then pin. Override events carry the engine
    /// FName in eventName, custom events report "None" there and keep their name on the title's
    /// first line, so both spellings are compared.
    /// </summary>
    private static void ExpectEventHandlerBody(TestContext ctx, string assetPath, string eventName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new
        {
            path = assetPath, graphName = "EventGraph",
        });
        ctx.AssertTrue(GetBool(listed, "found"),
            $"list_blueprint_graph EventGraph on {assetPath}: {GetStr(listed, "reason")}");

        JsonNode? entry = null;
        var connections = new JsonArray();
        foreach (var graph in listed["response"]?["graphs"]?.AsArray() ?? new JsonArray())
        {
            foreach (var node in graph?["nodes"]?.AsArray() ?? new JsonArray())
            {
                string cls = node?["class"]?.GetValue<string>() ?? "";
                if (cls != "K2Node_Event" && cls != "K2Node_CustomEvent")
                    continue;
                string engineName = node?["eventName"]?.GetValue<string>() ?? "";
                string titleName = (node?["title"]?.GetValue<string>() ?? "").Split('\n')[0].Trim();
                if (engineName.Equals(eventName, StringComparison.Ordinal)
                    || titleName.Equals(eventName, StringComparison.Ordinal))
                {
                    entry = node;
                }
            }
            foreach (var wire in graph?["connections"]?.AsArray() ?? new JsonArray())
                connections.Add(wire?.DeepClone());
        }

        ctx.AssertTrue(entry is not null,
            $"{assetPath}: no event node named '{eventName}' in EventGraph; reads: {listed.ToJsonString()}");
        string id = entry?["id"]?.GetValue<string>() ?? "";
        bool fed = connections.Any(w => (w?["fromNode"]?.GetValue<string>() ?? "") == id
            && (w?["fromPin"]?.GetValue<string>() ?? "").Equals("then", StringComparison.OrdinalIgnoreCase));
        ctx.AssertTrue(fed,
            $"{assetPath} {eventName}: the event body is missing - nothing is wired off its then pin. " +
            $"Connections: {connections.ToJsonString()}");
    }

    /// <summary>
    /// Asserts that a function graph's body reaches its return node: the listing must carry a wire
    /// into the K2Node_FunctionResult node's execute pin.
    ///
    /// The framework alone never saw this: a body wired from the entry and never wired onward to the
    /// result node still compiles, emitting only a non-blocking warning ("ReturnNode Exec pin has no
    /// connections"), so the case reported PASS while the owner opened Umg_Hud1_A and found every
    /// handler's return node unconnected (owner visual 2026-11-28). The DSL side links its handlers,
    /// which is why the two channels looked different. The check reads the listing rather than the
    /// asset's own IR so it works on the A side as authored, step by step.
    /// </summary>
    private static void ExpectReturnNodeFed(TestContext ctx, string assetPath, string graphName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new { path = assetPath, graphName });
        ctx.AssertTrue(GetBool(listed, "found"),
            $"list_blueprint_graph {graphName} on {assetPath}: {GetStr(listed, "reason")}");

        string resultId = "";
        var connections = new JsonArray();
        foreach (var graph in listed["response"]?["graphs"]?.AsArray() ?? [])
        {
            foreach (var node in graph?["nodes"]?.AsArray() ?? [])
            {
                if ((node?["class"]?.GetValue<string>() ?? "").Contains("FunctionResult", StringComparison.Ordinal))
                {
                    resultId = node?["id"]?.GetValue<string>() ?? "";
                }
            }
            foreach (var wire in graph?["connections"]?.AsArray() ?? [])
            {
                connections.Add(wire?.DeepClone());
            }
        }
        ctx.AssertTrue(resultId != "",
            $"{assetPath} {graphName}: no FunctionResult node in the read-back");

        bool fed = connections.Any(wire => (wire?["toNode"]?.GetValue<string>() ?? "") == resultId
            && (wire?["toPin"]?.GetValue<string>() ?? "").Equals("execute", StringComparison.OrdinalIgnoreCase));
        ctx.AssertTrue(fed,
            $"{assetPath} {graphName}: the return node is not fed - nothing is wired into its execute pin. " +
            $"Connections: {connections.ToJsonString()}");
    }

    private static JsonArray ListWidgetGraph(TestContext ctx, string assetPath, string graphName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new
        {
            path = assetPath,
            graphName,
        });
        ctx.AssertTrue(GetBool(listed, "found"),
            $"list_blueprint_graph {graphName} on {assetPath}: {GetStr(listed, "reason")}");

        var nodes = new JsonArray();
        foreach (var graph in listed["response"]?["graphs"]?.AsArray() ?? [])
        {
            foreach (var node in graph?["nodes"]?.AsArray() ?? [])
            {
                nodes.Add(node?.DeepClone());
            }
        }
        return nodes;
    }
}
