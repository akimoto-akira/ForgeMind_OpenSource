// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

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
//     against BottomLeft / BottomRight); the "Spacer or slot padding, both once"
//     step is kept on both channels.
//   * Texture references use StarterContent assets (user ruling): T_Concrete_Grime_D /
//     T_Brick_Cut_Stone_D / T_Metal_Gold_D.
//   * No mis-touch comparison (VerifyIrSnapshot) here - inserted only when the user
//     names the file (spec section 9).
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

    // Q1: HUD with four regions, legal canvas aligns, a Spacer, and four function graphs.
    private static void BuildQ1_HudOneScreen(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Hud1_A";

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
            value = "(R=1,G=0.2,B=0.2,A=1)",
        }), "set", "set_component_property HealthText ColorAndOpacity");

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

        // interaction prompt: collapsed, lifted by slot padding (the doc's padding half)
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
            path = a1, widget = "InteractionPrompt", property = "padding",
            value = new { left = 0.0, top = 0.0, right = 0.0, bottom = 120.0 },
        }), "set", "set_widget_slot_property InteractionPrompt padding=(0,0,0,120)");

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

        // four handler graphs, each with its executed node (the proven No. 138 shape)
        foreach (string handler in new[]
        {
            "UpdateHealth", "UpdateAmmo", "ShowInteractionPrompt", "HideInteractionPrompt",
        })
        {
            var f = CreateWidgetFunction(ctx, a1, handler);
            var print = AddNode(ctx, a1, handler, "PrintString", 300, 0, "KismetSystemLibrary");
            SetPinDefault(ctx, a1, print.nodeId, "InString", "hud:" + handler);
            Connect(ctx, a1, f.EntryId, "then", print.nodeId, "execute");
        }

        CompileAndSave(ctx, a1);

        var children = EditorCall(ctx, "list_widget_children", new { path = a1 });
        StepOk(ctx, children, "found", "list_widget_children Umg_Hud1_A");
        ctx.AssertTrue(TryGetInt(children, "count", out var count) && count == 9,
            $"list_widget_children Umg_Hud1_A: expected 9 widgets, got {count}");


        // -- B-side: one Create pass, aligns inside the legal set, same Spacer --
        const string b1 = "/Game/Tests/UE5_0/Umg_Hud1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Hud1_B");
        ExpectSameWidgetIr(ctx, a1, b1, "Crosshair");
        ExpectSameWidgetIr(ctx, a1, b1, "InteractionPrompt", slot: true);
        ExpectSameWidgetIr(ctx, a1, b1, "BottomGap");
    }

    // Q3: one DSL payload, three blocks across two domains, block order kept;
    // the widget references the material built earlier in the same payload.
    private static void BuildQ3_CrossDomainBatch(TestContext ctx)
    {
        // -- A-side: the same three assets, step by step --
        const string aMat = "/Game/Tests/UE5_0/M_BarFill_A";
        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = aMat, domain = "Surface", blendMode = "Opaque",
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
            toPin = "Roughness",
        }), "connected", "connect FillAmount -> Material.Roughness");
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
        ExpectSameWidgetIr(ctx, aEntry, "/Game/Tests/UE5_0/Umg_BarEntry_B", "EntryFill");
        ExpectSameWidgetIr(ctx, aBatch, "/Game/Tests/UE5_0/Umg_Batch1_B", "HealthFill");
    }

    // Q4: three RPG screens - main menu, dialogue, settings - with handler graphs.
    private static void BuildQ4_RpgThreeScreens(TestContext ctx)
    {
        // -- main menu --
        const string aMenu = "/Game/Tests/UE5_0/Umg_RpgMenu_A";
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
        foreach ((string btn, string text) in new[]
        {
            ("NewGameBtn", "New Game"),
            ("LoadGameBtn", "Load Game"),
            ("SettingsBtn", "Settings"),
            ("QuitBtn", "Quit"),
        })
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
        foreach (string handler in new[] { "OnNewGame", "OnLoadGame", "OnSettings", "OnQuit" })
        {
            var f = CreateWidgetFunction(ctx, aMenu, handler);
            var print = AddNode(ctx, aMenu, handler, "PrintString", 300, 0, "KismetSystemLibrary");
            SetPinDefault(ctx, aMenu, print.nodeId, "InString", "menu:" + handler);
            Connect(ctx, aMenu, f.EntryId, "then", print.nodeId, "execute");
        }
        CompileAndSave(ctx, aMenu);

        // -- dialogue --
        const string aDialog = "/Game/Tests/UE5_0/Umg_RpgDialog_A";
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
        var dialogContinue = CreateWidgetFunction(ctx, aDialog, "OnContinue");
        var dialogPrint = AddNode(ctx, aDialog, "OnContinue", "PrintString", 300, 0, "KismetSystemLibrary");
        SetPinDefault(ctx, aDialog, dialogPrint.nodeId, "InString", "dialog:OnContinue");
        Connect(ctx, aDialog, dialogContinue.EntryId, "then", dialogPrint.nodeId, "execute");
        CompileAndSave(ctx, aDialog);

        // -- settings --
        const string aSettings = "/Game/Tests/UE5_0/Umg_RpgSettings_A";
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
        foreach (string handler in new[] { "OnVolumeChanged", "OnQualityChanged" })
        {
            var f = CreateWidgetFunction(ctx, aSettings, handler);
            var print = AddNode(ctx, aSettings, handler, "PrintString", 300, 0, "KismetSystemLibrary");
            SetPinDefault(ctx, aSettings, print.nodeId, "InString", "settings:" + handler);
            Connect(ctx, aSettings, f.EntryId, "then", print.nodeId, "execute");
        }
        // OnClose carries the doc's RemoveFromParent call as a chained node
        var closeF = CreateWidgetFunction(ctx, aSettings, "OnClose");
        var closePrint = AddNode(ctx, aSettings, "OnClose", "PrintString", 300, 0, "KismetSystemLibrary");
        SetPinDefault(ctx, aSettings, closePrint.nodeId, "InString", "settings:OnClose");
        var removeFromParent = AddNode(ctx, aSettings, "OnClose", "RemoveFromParent", 450, 0, "UserWidget");
        Connect(ctx, aSettings, closeF.EntryId, "then", closePrint.nodeId, "execute");
        Connect(ctx, aSettings, closePrint.nodeId, "then", removeFromParent.nodeId, "execute");
        Connect(ctx, aSettings, removeFromParent.nodeId, "then", closeF.ResultId, "execute");
        CompileAndSave(ctx, aSettings);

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
    }

    // =====================================================================
    // local helpers (the shape cases 138 / 146 use)
    // =====================================================================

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
                entryId = node["nodeId"]?.GetValue<string>() ?? "";
            }
            else if (cls.Contains("FunctionResult", StringComparison.Ordinal))
            {
                resultId = node["nodeId"]?.GetValue<string>() ?? "";
            }
        }
        ctx.AssertTrue(entryId != "" && resultId != "",
            $"create_function_graph {funcName} on {assetPath}: entry/result nodes not found");
        return (entryId, resultId);
    }

    private static JsonArray ListWidgetGraph(TestContext ctx, string assetPath, string graphName)
    {
        var listed = EditorCall(ctx, "list_blueprint_graph", new
        {
            path = assetPath,
            graph = graphName,
        });
        StepOk(ctx, listed, "success", $"list_blueprint_graph {assetPath} {graphName}");
        return listed["response"]?["nodes"]?.AsArray() ?? [];
    }
}
