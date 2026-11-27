// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 131 - UMG Size Scale And Cached Container (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - size, scale and cached container"
//             (Tasks UMG group; the doc file name is the Chinese phrase for that,
//             which cannot be written in source)
//
// USizeBox, UScaleBox, UBackgroundBlur, URetainerBox, UInvalidationBox - all
// UContentWidget subclasses - with UImage, UCanvasPanel, UVerticalBox, UTextBlock
// (UE 5.0.3 Runtime/UMG/Public/Components/*.h).
//
// Verification chain (spec section 6, done before writing):
//   * SizeBox.h pairs every override value with a bOverride_* bitfield
//     (WidthOverride/HeightOverride/MinDesiredWidth/... and MinAspectRatio/MaxAspectRatio);
//     writing the value without the switch leaves it unapplied, so both channels write the pair.
//   * ScaleBox reads EStretch and EStretchDirection from Slate's SScaleBox.h -
//     EStretch { None, Fill, ScaleToFit, ScaleToFitX, ScaleToFitY, ScaleToFill, ScaleBySafeZone,
//     UserSpecified } and EStretchDirection { Both, DownOnly, UpOnly }. 5.0 has no KeepAspect or
//     KeepSize, so those are not used here.
//   * RetainerBox.h declares bRetainRender / RenderOnInvalidation / RenderOnPhase / Phase /
//     PhaseCount / EffectMaterial / TextureParameter; InvalidationBox.h declares bCanCache.
//   * Engine fact that contradicts the requirement documents, and is the reason question 4 says
//     what it says: 5.0.3 has no URetainerBoxSlot and no UInvalidationBoxSlot (SpkTool "class" on
//     both -> 0 matches). Both containers inherit the generic UPanelSlot through UContentWidget,
//     so the DSL must not spell a RetainerBoxSlot, and a slot attribute on them is written with the
//     generic vocabulary.
//   * BackgroundBlur keeps Padding and the alignments on the widget itself, not on its slot.
//   * Step contract as in No. 129: widget properties through set_component_property, slot
//     attributes through set_widget_slot_property, tree through add_widget_child.
//   * ForgeMind.SpkTool "translate" on every B-side block below -> 0 diagnostics.
//
// Doc/engine divergences (the engine form wins over the doc wording):
//   * Domain Support §2.1 writes the RetainerBox cache setting as one container-level retainerPhase;
//     5.0 splits it into RenderOnPhase / Phase / PhaseCount, so question 4 authors the three real
//     fields on both channels.
//   * Question 3's DSL spells CornerRadius as new FVector(4, 4, 0). The engine field is FVector4
//     (BackgroundBlur.h), so a three-component form cannot carry a fourth value. The task doc's A-step
//     list neither writes CornerRadius nor aligns the label, while its own B fragment states both and
//     the question's verification note asks for cross-channel equality; per the rule No. 130 question 1
//     applies to the same kind of self-contradiction, the two writes are authored on the A side. The
//     A-side object uses the translator's own spelling - lowercase x/y/z, three components - so what
//     the comparison judges is the three-versus-four shape and not a step that was never issued. The
//     fourth component is left to whatever both channels agree on, never one silently trimmed.
//   * Question 4 authors RenderOnInvalidation on both channels even though the task doc's step list
//     omits it. The engine default is already false, so skipping it would still have made the stored
//     assets equal - which is the reason it was not skipped: an A/B question compares what each side
//     DID, not only what each side ended up with, and a coincidence of defaults is not a verification.
//   * Question 5 is the capacity negative case: IR rules section 8.2 makes an over-capacity add
//     report PANEL_SLOT_CAPACITY_EXCEEDED. The A side asserts that refusal on its direct command.
//     The B side never pre-assumes an error - no case does: the shared ApplyDsl checkpoint throws
//     the moment any patchResults entry reports a refusal, so the DSL side is authored in its
//     valid single-child form and the case pins the invariant both spaces require - the stored
//     asset never ends up holding two children in a single-content container.
//
// Mis-touch comparison (VerifyIrSnapshot) on every A and B asset: inserted per user instruction
// 2026-11-18; baselines persist under TestRuns/{engine version}/ and are created on the first run.
// Coverage is the construction flags plus the cross-channel IR comparison; what the asset should
// contain is the user's visual call (collaboration spec section 2).
// =========================================================================

public sealed class Umg_SizeScaleCached : ITestCase
{
    public string Name => "UMG Size Scale And Cached Container (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 131;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_SizeBoxOverrides(ctx);
        BuildQ2_ScaleBoxStretch(ctx);
        BuildQ3_BackgroundBlur(ctx);
        BuildQ4_RetainerAndInvalidationBoxes(ctx);
        BuildQ5_SingleContentCapacity(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: SizeBox - value plus its bOverride_ switch, both channels
    // =====================================================================

    private static void BuildQ1_SizeBoxOverrides(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Size1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Size1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "SizeBox", name = "Root",
        }), "added", "add_widget_child SizeBox Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "Image", name = "Portrait", parent = "Root",
        }), "added", "add_widget_child Image Portrait inside SizeBox");

        // every value arrives with its switch - a number without bOverride_* is not applied
        foreach ((string flag, string value, double amount) in new (string, string, double)[]
        {
            ("bOverride_WidthOverride", "WidthOverride", 200.0),
            ("bOverride_HeightOverride", "HeightOverride", 120.0),
            ("bOverride_MinAspectRatio", "MinAspectRatio", 1.5),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a1, component = "Root", property = flag, value = true,
            }), "set", $"set_component_property Root {flag}=true");
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a1, component = "Root", property = value, value = amount,
            }), "set", $"set_component_property Root {value}={amount}");
        }

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);
        // a single-content container takes the one image; both channels state it here

        // -- B-side: DSL --
        const string b1 = "/Game/Tests/UE5_0/Umg_Size1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Size1_B");
        VerifyIrSnapshot(ctx, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "Root");
    }

    // =====================================================================
    // Q2: ScaleBox - stretch rule, direction, inherited scale
    // =====================================================================

    private static void BuildQ2_ScaleBoxStretch(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Scale1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Scale1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "ScaleBox", name = "Root",
        }), "added", "add_widget_child ScaleBox Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "CanvasPanel", name = "DesignSurface", parent = "Root",
        }), "added", "add_widget_child CanvasPanel DesignSurface inside ScaleBox");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "Root", property = "Stretch", value = "ScaleToFit",
        }), "set", "set_component_property Root Stretch=ScaleToFit");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "Root", property = "StretchDirection", value = "Both",
        }), "set", "set_component_property Root StretchDirection=Both");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "Root", property = "IgnoreInheritedScale", value = true,
        }), "set", "set_component_property Root IgnoreInheritedScale=true");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "TextBlock", name = "ScaledText", parent = "DesignSurface",
        }), "added", "add_widget_child TextBlock ScaledText under DesignSurface");
        SetWidgetText(ctx, a2, "ScaledText", "UmgScale1", "Design at 1080p");

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);

        // -- B-side: DSL --
        const string b2 = "/Game/Tests/UE5_0/Umg_Scale1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Scale1_B");
        VerifyIrSnapshot(ctx, b2);
        ExpectSameWidgetIr(ctx, a2, b2, "Root");
        // the canvas slot inside a scale box carries the alignment the DSL asked for
        ExpectSameWidgetIr(ctx, a2, b2, "ScaledText", slot: true);
    }

    // =====================================================================
    // Q3: BackgroundBlur - strength, radius switch, alpha
    // =====================================================================

    private static void BuildQ3_BackgroundBlur(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Blur1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Blur1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "BackgroundBlur", name = "Root",
        }), "added", "add_widget_child BackgroundBlur Root");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "BlurStrength", value = 12.0,
        }), "set", "set_component_property Root BlurStrength=12");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "bOverrideAutoRadiusCalculation", value = true,
        }), "set", "set_component_property Root bOverrideAutoRadiusCalculation=true");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "BlurRadius", value = 8,
        }), "set", "set_component_property Root BlurRadius=8");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "bApplyAlphaToBlur", value = true,
        }), "set", "set_component_property Root bApplyAlphaToBlur=true");

        // CornerRadius is an FVector4 in the engine (BackgroundBlur.h), and the bridge refuses
        // any vector assignment whose component count differs from the target: no padding, no
        // trimming. Both channels therefore author all four components, spelled the way the
        // translator spells new FVector4(4, 4, 0, 0) - lowercase x/y/z/w - so both channels
        // hand the bridge the same object and the comparison is about storage.
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "CornerRadius",
            value = new { x = 4.0, y = 4.0, z = 0.0, w = 0.0 },
        }), "set", "set_component_property Root CornerRadius=(x=4,y=4,z=0,w=0)");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "VerticalBox", name = "Content", parent = "Root",
        }), "added", "add_widget_child VerticalBox Content inside BackgroundBlur");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "TextBlock", name = "MenuTitle", parent = "Content",
        }), "added", "add_widget_child TextBlock MenuTitle under Content");
        SetWidgetText(ctx, a3, "MenuTitle", "UmgBlur1", "PAUSED");

        // Same omission one layer down: the DSL aligns the label with Slot(HAlign_Center) while the
        // step list left it at the box slot default. Written here with the slot vocabulary the command
        // takes, because BackgroundBlur keeps its own alignment on the widget but the label's placement
        // belongs to the UVerticalBoxSlot the text was attached with.
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3, widget = "MenuTitle", property = "hAlign", value = "HAlign_Center",
        }), "set", "set_widget_slot_property MenuTitle hAlign=HAlign_Center");

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);

        // -- B-side: DSL --
        const string b3 = "/Game/Tests/UE5_0/Umg_Blur1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Blur1_B");
        VerifyIrSnapshot(ctx, b3);
        // Both channels author the full four-component FVector4; the bridge refuses any
        // assignment that would pad or trim a vector, so landing on one stored value here
        // is enforced by rejection, not assumed by silent conversion.
        ExpectSameWidgetIr(ctx, a3, b3, "Root");
        ExpectSameWidgetIr(ctx, a3, b3, "MenuTitle", slot: true);
    }

    // =====================================================================
    // Q4: RetainerBox and InvalidationBox - cache and phase, no slot class
    // =====================================================================

    private static void BuildQ4_RetainerAndInvalidationBoxes(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Retainer1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Retainer1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "RetainerBox", name = "Root",
        }), "added", "add_widget_child RetainerBox Root");

        foreach ((string property, object value) in new (string, object)[]
        {
            ("bRetainRender", true),
            // Stated by the DSL fragment, so stated here too. Leaving it out would have made the two
            // halves agree only because URetainerBox's constructor already sets RenderOnInvalidation to
            // false: same result, different work, and the pair of operation spaces exists precisely to
            // catch that difference.
            ("RenderOnInvalidation", false),
            ("RenderOnPhase", true),
            ("Phase", 1),
            ("PhaseCount", 4),
            ("TextureParameter", "RetainerTexture"),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a4, component = "Root", property, value,
            }), "set", $"set_component_property Root {property}={value}");
        }

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "InvalidationBox", name = "CachedChild", parent = "Root",
        }), "added", "add_widget_child InvalidationBox CachedChild inside RetainerBox");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4, component = "CachedChild", property = "bCanCache", value = true,
        }), "set", "set_component_property CachedChild bCanCache=true");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "TextBlock", name = "HeavyText", parent = "CachedChild",
        }), "added", "add_widget_child TextBlock HeavyText inside CachedChild");
        SetWidgetText(ctx, a4, "HeavyText", "UmgRetainer1", "Cached content");

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);

        // 5.0 has no URetainerBoxSlot: asking for one on the generic slot vocabulary has to be
        // refused, which is what pins the documents' claim about a dedicated slot class
        var badSlot = EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a4, widget = "CachedChild", property = "retainerPhase", value = true,
        });
        ctx.AssertTrue(!GetBool(badSlot, "set"),
            $"RetainerBox has no dedicated slot class in 5.0.3 and retainerPhase is not a slot " +
            $"attribute, yet set_widget_slot_property accepted it for {a4}: {badSlot.ToJsonString()}");

        // -- B-side: DSL --
        const string b4 = "/Game/Tests/UE5_0/Umg_Retainer1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Retainer1_B");
        VerifyIrSnapshot(ctx, b4);
        ExpectSameWidgetIr(ctx, a4, b4, "Root");
    }

    // =====================================================================
    // Q5: capacity negative - a second content in a single-content container
    // =====================================================================

    private static void BuildQ5_SingleContentCapacity(TestContext ctx)
    {
        const string a5 = "/Game/Tests/UE5_0/Umg_Capacity1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a5, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Capacity1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "SizeBox", name = "Root",
        }), "added", "add_widget_child SizeBox Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "Image", name = "First", parent = "Root",
        }), "added", "add_widget_child Image First inside SizeBox");

        // IR Rules §8.2: an over-capacity add answers PANEL_SLOT_CAPACITY_EXCEEDED. SizeBox holds one
        // child through UContentWidget, so the second one is refused, not appended.
        var second = EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "Image", name = "Second", parent = "Root",
        });
        ctx.AssertTrue(!GetBool(second, "added"),
            $"a SizeBox takes one child (IR Rules §8.2 PANEL_SLOT_CAPACITY_EXCEEDED) yet the second " +
            $"add was accepted for {a5}: {second.ToJsonString()}");

        CompileAndSave(ctx, a5);
        VerifyIrSnapshot(ctx, a5);

        // -- B-side: DSL in its valid single-child form. The case does not pre-assume a
        // refusal on this channel: ApplyDsl's shared checkpoint throws the moment the bridge
        // reports one (fixed patchResults contract: success=false + errorCode), so a refusal
        // here is an unexpected error and fails the distribution before save_asset. --
        const string b5 = "/Game/Tests/UE5_0/Umg_Capacity1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_Capacity1_B");
        VerifyIrSnapshot(ctx, b5);

        // the invariant the question asks for: a single-content container does not end up holding
        // two children in either space - one refusal, one silent acceptance would fail right here.
        // That sentence needs a comparison to hold it, and until now nothing ran one: the A side
        // asserted its own refusal, then the B asset was saved and dropped. Comparing Root's subtree
        // is the whole invariant - it carries the child list, so a second image that arrived only on
        // the DSL side shows up here instead of passing quietly.
        ExpectSameWidgetIr(ctx, a5, b5, "Root");
    }
}
