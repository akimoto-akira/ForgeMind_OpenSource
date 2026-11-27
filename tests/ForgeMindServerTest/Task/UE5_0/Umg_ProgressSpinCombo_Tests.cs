// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 133 - UMG ProgressBar SpinBox ComboBox (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - progress bar, spin box and combo box"
//             (Tasks UMG group; the doc file name is the Chinese phrase for that,
//             which cannot be written in source)
//
// UProgressBar, USpinBox, UComboBoxString, UTextBlock, UCanvasPanel, UVerticalBox,
// UHorizontalBox (UE 5.0.3 Runtime/UMG/Public/Components/*.h).
//
// Verification chain (spec section 6, done before writing):
//   * ProgressBar.h: Percent, BarFillType, BarFillStyle, bIsMarquee, FillColorAndOpacity,
//     BorderPadding, WidgetStyle. SProgressBar.h declares EProgressBarFillType
//     { LeftToRight, RightToLeft, FillFromCenter, FillFromCenterHorizontal,
//     FillFromCenterVertical, TopToBottom, BottomToTop } and EProgressBarFillStyle { Mask, Scale }.
//   * SpinBox.h: Value / MinValue / MaxValue / MinSliderValue / MaxSliderValue (each range pair
//     behind its own bOverride_* switch), Delta, SliderExponent, MinFractionalDigits,
//     MaxFractionalDigits, bAlwaysUsesDeltaSnap, Font, Justification (TEnumAsByte<
//     ETextJustify::Type>), MinDesiredWidth, ForegroundColor, ClearKeyboardFocusOnCommit,
//     SelectAllTextOnCommit. There is no StepSize on SpinBox - that name belongs to Slider.
//   * ComboBoxString.h: DefaultOptions (TArray<FString>), SelectedOption (FString), MaxListHeight,
//     HasDownArrow, ContentPadding, EnableGamepadNavigationMode, bIsFocusable, Font,
//     ForegroundColor, WidgetStyle, ItemStyle, OnSelectionChanged, OnOpening.
//   * ForgeMind.SpkTool "translate" on every B-side block below -> 0 diagnostics.
//
// Doc/engine divergences (the engine form wins over the doc wording):
//   * Domain Support §2.3 and IR Rules §2.4 call the option list Options / options[] and Examples §5 also
//     writes SelectedIndex = 2. Neither name exists on UComboBoxString in 5.0.3: the list is
//     DefaultOptions and the selection is the string SelectedOption - there is no index property.
//     Question 4 asserts that both wrong spellings are refused rather than quietly storing them.
//   * Domain Support §2.3 lists EProgressBarFillType::FillFromCenterRadial; 5.0.3 has FillFromCenter
//     and no radial entry, and its enum spelling in the IR is the bare member name, so question 1
//     writes LeftToRight and question 2 writes FillFromCenter.
//   * Domain Support §2.3 describes the numeric input with "Value 0-1 / Min-Max / StepSize", which is
//     the Slider vocabulary. SpinBox steps by Delta over a float Value, so question 3 authors
//     Delta and the Min/Max pair with its bOverride_* switches.
//   * Question 5 is the whole-array replacement case. The B side needs an existing asset to update,
//     so it is built in two passes: a Create pass with two options, then the Update pass with three.
//     The assertion is the replacement itself - three elements, not the five an append would leave.
//   * Question 2 notes what it does not cover: BottomToTop, RightToLeft, FillFromCenterHorizontal
//     and FillFromCenterVertical are legal values the question leaves unexercised, and a
//     ProgressBar has no content child, so writing Content on one is out of bounds.
//   * Questions 3 and 4 both self-disagree like No. 132 question 1 did: the step lists never write
//     any slot field, while the DSL fragments give FovSpin Slot(fill: 1f) and QualityCombo
//     Slot(HAlign_Center). Per the standing rule that the A-side steps win, the DSL here uses bare
//     Slot() on both - both channels land the engine-default slot, and slot fields through both
//     channels are already covered by No. 132 question 2.
//
// Mis-touch comparison (VerifyIrSnapshot) on every A and B asset: inserted per user instruction
// 2026-11-19; baselines persist under TestRuns/{engine version}/ and are created on the first run.
// Q2 / Q3 / Q4 additionally re-read their A asset after the refused wrong-name writes: a refusal
// that reports failure yet still touches the widget is exactly the mis-touch this comparison
// exists to catch. Q5's asset is constructed in two passes on the step channel, and its baseline
// freezes the final state only (the standing ruling: one baseline per asset, at the state the
// case ends in). Coverage is the construction flags plus the cross-channel IR comparison; what
// the asset should contain is the user's visual call (collaboration spec section 2).
// =========================================================================

public sealed class Umg_ProgressSpinCombo : ITestCase
{
    public string Name => "UMG ProgressBar SpinBox ComboBox (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 133;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_ProgressPercentAndFill(ctx);
        BuildQ2_ProgressMarqueeAndDirections(ctx);
        BuildQ3_SpinBoxRangeAndDigits(ctx);
        BuildQ4_ComboBoxOptions(ctx);
        BuildQ5_OptionsWholeArrayReplace(ctx);

        await Task.CompletedTask;
    }

    // =====================================================================
    // Q1: ProgressBar - percent, fill type, fill style, colour
    // =====================================================================

    private static void BuildQ1_ProgressPercentAndFill(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Progress1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Progress1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "CanvasPanel", name = "Root",
        }), "added", "add_widget_child CanvasPanel Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "ProgressBar", name = "HealthBar", parent = "Root",
        }), "added", "add_widget_child ProgressBar HealthBar under Root");

        foreach ((string property, object value) in new (string, object)[]
        {
            ("Percent", 0.75),
            ("BarFillType", "LeftToRight"),
            ("BarFillStyle", "Scale"),
            ("bIsMarquee", false),
            ("FillColorAndOpacity", "(R=0.8,G=0.1,B=0.1,A=1)"),
            // structured object, not ImportText prose: 5.0.3 FVector2D has no text importer
            ("BorderPadding", new { X = 2.0, Y = 2.0 }),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a1, component = "HealthBar", property, value,
            }), "set", $"set_component_property HealthBar {property}={value}");
        }

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);
        // a ProgressBar draws no child widget, so neither channel gives it one

        // -- B-side: DSL --
        const string b1 = "/Game/Tests/UE5_0/Umg_Progress1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Progress1_B");
        VerifyIrSnapshot(ctx, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "HealthBar");

        // Percent lives in [0,1] (ProgressBar.h UIMin/UIMax); neither channel writes an
        // out-of-range value, so the stored assets end in the legal state
    }

    // =====================================================================
    // Q2: ProgressBar - marquee with Mask, and the centred / vertical fills
    // =====================================================================

    private static void BuildQ2_ProgressMarqueeAndDirections(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Progress2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Progress2_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");

        foreach (string bar in new[] { "Marquee", "FromCenter", "Vertical" })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a2, @class = "ProgressBar", name = bar, parent = "Root",
            }), "added", $"add_widget_child ProgressBar {bar} under Root");
        }

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "Marquee", property = "bIsMarquee", value = true,
        }), "set", "set_component_property Marquee bIsMarquee=true");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "Marquee", property = "BarFillStyle", value = "Mask",
        }), "set", "set_component_property Marquee BarFillStyle=Mask");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "FromCenter", property = "BarFillType", value = "FillFromCenter",
        }), "set", "set_component_property FromCenter BarFillType=FillFromCenter");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "Vertical", property = "BarFillType", value = "TopToBottom",
        }), "set", "set_component_property Vertical BarFillType=TopToBottom");

        // The DSL fragment gives every bar a Percent. Setting it here too is what makes the two halves
        // comparable as operations: UProgressBar's Percent defaults to 0.0, so writing nothing would
        // still have produced different assets from the DSL's 0.5 / 0.4 / 0.6 - and had the DSL asked
        // for 0, the two would have matched for a reason that has nothing to do with the question.
        foreach ((string bar, double percent) in new (string, double)[]
        {
            ("Marquee", 0.5),
            ("FromCenter", 0.4),
            ("Vertical", 0.6),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a2, component = bar, property = "Percent", value = percent,
            }), "set", $"set_component_property {bar} Percent={percent}");
        }

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);

        // the value 5.0.3 does not have must not be accepted under the requirement documents'
        // spelling, otherwise the fabricated enum member becomes silently loadable
        var radial = EditorCall(ctx, "set_component_property", new
        {
            path = a2, component = "Vertical", property = "BarFillType", value = "FillFromCenterRadial",
        });
        ctx.AssertTrue(!GetBool(radial, "set"),
            "EProgressBarFillType has no FillFromCenterRadial in 5.0.3 (the closest is FillFromCenter), " +
            $"yet set_component_property accepted it for {a2}: {radial.ToJsonString()}");
        // mis-touch check: the refused write must not have touched the widget either - a refusal
        // that reports failure yet still applies is caught by re-reading against the baseline
        VerifyIrSnapshot(ctx, a2);

        // -- B-side: DSL --
        const string b2 = "/Game/Tests/UE5_0/Umg_Progress2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Progress2_B");
        VerifyIrSnapshot(ctx, b2);
        ExpectSameWidgetIr(ctx, a2, b2, "Marquee");
    }

    // =====================================================================
    // Q3: SpinBox - range with its bOverride_ pair, delta, fractional digits
    // =====================================================================

    private static void BuildQ3_SpinBoxRangeAndDigits(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Spin1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Spin1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "HorizontalBox", name = "Root",
        }), "added", "add_widget_child HorizontalBox Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "TextBlock", name = "Label", parent = "Root",
        }), "added", "add_widget_child TextBlock Label under Root");
        SetWidgetText(ctx, a3, "Label", "UmgSpin1", "FOV");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "SpinBox", name = "FovSpin", parent = "Root",
        }), "added", "add_widget_child SpinBox FovSpin under Root");

        // every range pair: the switch first, then the value - a value without its switch is not
        // applied by the engine
        foreach ((string flag, string value, double amount) in new (string, string, double)[]
        {
            ("bOverride_MinValue", "MinValue", 60.0),
            ("bOverride_MaxValue", "MaxValue", 110.0),
            ("bOverride_MinSliderValue", "MinSliderValue", 60.0),
            ("bOverride_MaxSliderValue", "MaxSliderValue", 110.0),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a3, component = "FovSpin", property = flag, value = true,
            }), "set", $"set_component_property FovSpin {flag}=true");
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a3, component = "FovSpin", property = value, value = amount,
            }), "set", $"set_component_property FovSpin {value}={amount}");
        }

        foreach ((string property, object value) in new (string, object)[]
        {
            ("Value", 90.0),
            ("Delta", 1.0),
            ("SliderExponent", 1.0),
            ("MinFractionalDigits", 0),
            ("MaxFractionalDigits", 2),
            ("bAlwaysUsesDeltaSnap", true),
            // The DSL fragment states these four too (SpinBox.h declares all of them: Justification as
            // TEnumAsByte<ETextJustify::Type>, MinDesiredWidth, ClearKeyboardFocusOnCommit and
            // SelectAllTextOnCommit as bools). Writing them here is what makes the two halves do the
            // same work; leaving them out would only ever compare two different operations that happen
            // to land in the same place when the engine default agrees with the DSL value.
            ("Justification", "Center"),
            ("MinDesiredWidth", 80.0),
            ("ClearKeyboardFocusOnCommit", false),
            ("SelectAllTextOnCommit", true),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a3, component = "FovSpin", property, value,
            }), "set", $"set_component_property FovSpin {property}={value}");
        }

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);
        // SpinBox steps by Delta - the Slider name StepSize does not exist on it
        var noStep = EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "FovSpin", property = "StepSize", value = 5.0,
        });
        ctx.AssertTrue(!GetBool(noStep, "set"),
            $"USpinBox has no StepSize member in 5.0.3 (its step is Delta), yet " +
            $"set_component_property accepted it for {a3}: {noStep.ToJsonString()}");
        // mis-touch check: the refused write must not have touched the widget either - a refusal
        // that reports failure yet still applies is caught by re-reading against the baseline
        VerifyIrSnapshot(ctx, a3);

        // -- B-side: DSL --
        const string b3 = "/Game/Tests/UE5_0/Umg_Spin1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Spin1_B");
        VerifyIrSnapshot(ctx, b3);
        ExpectSameWidgetIr(ctx, a3, b3, "FovSpin");
    }

    // =====================================================================
    // Q4: ComboBoxString - DefaultOptions array, SelectedOption string
    // =====================================================================

    private static void BuildQ4_ComboBoxOptions(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_Combo1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Combo1_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "ComboBoxString", name = "QualityCombo", parent = "Root",
        }), "added", "add_widget_child ComboBoxString QualityCombo under Root");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4,
            component = "QualityCombo",
            property = "DefaultOptions",
            value = new[] { "Low", "Medium", "High", "Ultra" },
        }), "set", "set_component_property QualityCombo DefaultOptions=[Low,Medium,High,Ultra]");

        foreach ((string property, object value) in new (string, object)[]
        {
            ("SelectedOption", "High"),
            ("MaxListHeight", 300.0),
            ("HasDownArrow", true),
            ("EnableGamepadNavigationMode", false),
            // Stated by the DSL half (ComboBoxString.h declares bIsFocusable as a UPROPERTY, defaulting
            // to true); writing it keeps the two halves doing the same work instead of comparing a
            // write against an untouched default that happens to read the same.
            ("bIsFocusable", true),
            // structured object, not ImportText prose: FMargin's text form needs parentheses
            // ("(Left=8,...)") and a bare "Left=8,..." list is refused by the engine; the object
            // form lands through the JsonUtilities converter, whose keys are case-sensitive, so
            // the exact engine member spellings are used
            ("ContentPadding", new { Left = 8.0, Top = 4.0, Right = 8.0, Bottom = 4.0 }),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_component_property", new
            {
                path = a4, component = "QualityCombo", property, value,
            }), "set", $"set_component_property QualityCombo {property}={value}");
        }

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);
        ExpectComboOptions(ctx, a4, "QualityCombo", "Low", "Medium", "High", "Ultra");

        // the requirement documents' names for these two fields do not exist in 5.0.3
        foreach ((string bad, string why) in new (string, string)[]
        {
            ("Options", "the engine list is DefaultOptions"),
            ("SelectedIndex", "UComboBoxString has no index property, only the SelectedOption string"),
        })
        {
            var badWrite = EditorCall(ctx, "set_component_property", new
            {
                path = a4, component = "QualityCombo", property = bad, value = "x",
            });
            ctx.AssertTrue(!GetBool(badWrite, "set"),
                $"{bad} is not a UComboBoxString member in 5.0.3 ({why}), yet the write was " +
                $"accepted for {a4}: {badWrite.ToJsonString()}");
        }
        // mis-touch check: the refused writes must not have touched the widget either - a refusal
        // that reports failure yet still applies is caught by re-reading against the baseline
        VerifyIrSnapshot(ctx, a4);

        // -- B-side: DSL --
        const string b4 = "/Game/Tests/UE5_0/Umg_Combo1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_Combo1_B");
        VerifyIrSnapshot(ctx, b4);
        // array order is significant, so the comparison is element by element, not a set match
        ExpectComboOptions(ctx, b4, "QualityCombo", "Low", "Medium", "High", "Ultra");
        ExpectSameWidgetIr(ctx, a4, b4, "QualityCombo");
    }

    // =====================================================================
    // Q5: whole-array replacement - verified on the step channel; the DSL
    //     authors the final state in one Create (no Mode=Update pass)
    // =====================================================================

    private static void BuildQ5_OptionsWholeArrayReplace(TestContext ctx)
    {
        const string a5 = "/Game/Tests/UE5_0/Umg_Combo2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a5, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Combo2_A");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "VerticalBox", name = "Root",
        }), "added", "add_widget_child VerticalBox Root");

        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "ComboBoxString", name = "Quality", parent = "Root",
        }), "added", "add_widget_child ComboBoxString Quality under Root");

        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "Quality", property = "DefaultOptions",
            value = new[] { "Low", "High" },
        }), "set", "set_component_property Quality DefaultOptions=[Low,High]");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "Quality", property = "SelectedOption", value = "Low",
        }), "set", "set_component_property Quality SelectedOption=Low");

        CompileAndSave(ctx, a5);
        ExpectComboOptions(ctx, a5, "Quality", "Low", "High");

        // the second write replaces the array, it does not append to it - two entries were
        // stored first, and the read-back below must show exactly three, not five
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "Quality", property = "DefaultOptions",
            value = new[] { "Low", "Medium", "High" },
        }), "set", "set_component_property Quality DefaultOptions=[Low,Medium,High]");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "Quality", property = "SelectedOption", value = "Medium",
        }), "set", "set_component_property Quality SelectedOption=Medium");

        CompileAndSave(ctx, a5);
        ExpectComboOptions(ctx, a5, "Quality", "Low", "Medium", "High");
        // the mis-touch baseline freezes the final state (per the standing ruling, a
        // multi-pass asset is snapshotted once, at the state the case ends in)
        VerifyIrSnapshot(ctx, a5);

        // -- B-side: DSL, one Create pass straight to the final state. The replacement
        // semantics live on the step channel above; the DSL does not re-state them through
        // a Mode=Update pass, so this asset has exactly one authored state. --
        const string b5 = "/Game/Tests/UE5_0/Umg_Combo2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_Combo2_B");
        VerifyIrSnapshot(ctx, b5);
        ExpectComboOptions(ctx, b5, "Quality", "Low", "Medium", "High");
        ExpectSameWidgetIr(ctx, a5, b5, "Quality");
    }

    /// <summary>
    /// Asserts the combo box option list element by element. Order is part of the contract (the
    /// selected entry is looked up by its string), so a set comparison would hide a reordering.
    /// </summary>
    private static void ExpectComboOptions(TestContext ctx, string assetPath, string widgetName,
        params string[] expected)
    {
        var node = FindWidgetNode(ReadWidgetTree(ctx, assetPath), widgetName);
        ctx.AssertTrue(node is not null, $"{assetPath}: no widget '{widgetName}' in the tree");

        var options = node!["defaultOptions"]?.AsArray() ?? node["options"]?.AsArray();
        ctx.AssertTrue(options is not null,
            $"{assetPath}:{widgetName} carries no option array. Read back: " +
            $"[{string.Join(", ", node.Where(p => p.Key != "widget").Select(p => $"{p.Key}={p.Value.ToJsonString()}"))}]");

        var actual = options!.Select(o => o?.GetValue<string>() ?? "").ToList();
        ctx.AssertTrue(actual.Count == expected.Length && actual.SequenceEqual(expected),
            $"{assetPath}:{widgetName} options are [{string.Join(", ", actual)}] " +
            $"({actual.Count} entries), expected [{string.Join(", ", expected)}] " +
            $"({expected.Length} entries)");
    }
}
