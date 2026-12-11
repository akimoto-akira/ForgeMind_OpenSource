// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// UMG Widget commands (add_widget_child, remove_widget_child,
// set_widget_slot_property, list_widget_children) - the Widget Blueprint
// designer hierarchy and its panel-slot layout vocabulary.
//
// A Widget Blueprint stores its designer-time hierarchy in a UWidgetTree
// (UWidgetBlueprint::WidgetTree). Children are created through
// WidgetTree->ConstructWidget<T>() and attached through ParentPanel->AddChild(),
// which also creates the panel's slot object (a UPanelSlot subclass) that holds
// the layout attributes.
//
// The slot layer is why this file carries a vocabulary table of its own: the IR
// slot keys and the engine slot members do not share a namespace, and 5.0 is not
// 5.6. UMG/Public declares no EUMGLayoutType at all (searched across the module,
// zero hits), so the single "align" token of the UMG IR rules document, section 2.2 has to be
// decomposed onto HorizontalAlignment / VerticalAlignment - whose entry names are
// HAlign_* / VAlign_*, so a bare "Left" never imports. The members are spread
// unevenly over the slot classes too: padding is on every slot except
// UUniformGridSlot, zOrder only on UCanvasPanelSlot (the doc lists it for Overlay,
// which is the 5.6 shape), rowSpan/columnSpan/layer/nudge only on UGridSlot,
// sizeRule/sizeValue only on the two box slots, and WrapBox's setter is named
// SetNewLine while the IR key is forceNewLine. One table, one writer and one
// reader below, so the create path, the slot patch path and the read path cannot
// drift apart.

#include "ForgeMindBridgeClient.h"

#include "ForgeMindBlueprintUtils.h"

#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"
#include "Engine/Blueprint.h"
#include "JsonObjectConverter.h"
#include "Kismet2/BlueprintEditorUtils.h"
#include "Kismet2/KismetEditorUtilities.h"
#include "Materials/Material.h"
#include "Misc/DefaultValueHelper.h"
#include "Misc/Paths.h"
#include "UObject/UObjectGlobals.h"
#include "UObject/UnrealType.h"
// FTextProperty lives in its own header (UnrealType.h does not pull it in): the text interception
// below needs the complete type to cast to it and to call SetPropertyValue.
#include "UObject/TextProperty.h"
// FText::ChangeKey and FTextKey: a widget text is written as a whole {namespace, key, source}.
#include "Internationalization/Text.h"
#include "WidgetBlueprint.h"
#include "Blueprint/WidgetBlueprintGeneratedClass.h"
#include "Blueprint/UserWidget.h"
#include "Blueprint/WidgetTree.h"
#include "Components/Widget.h"
#include "Components/ContentWidget.h"
#include "Components/PanelWidget.h"
#include "Components/PanelSlot.h"
#include "Components/SlateWrapperTypes.h"
#include "Components/CanvasPanel.h"
#include "Components/CanvasPanelSlot.h"
#include "Components/GridPanel.h"
#include "Components/GridSlot.h"
#include "Components/UniformGridPanel.h"
#include "Components/UniformGridSlot.h"
#include "Components/HorizontalBox.h"
#include "Components/HorizontalBoxSlot.h"
#include "Components/VerticalBox.h"
#include "Components/VerticalBoxSlot.h"
#include "Components/Overlay.h"
#include "Components/OverlaySlot.h"
#include "Components/WrapBox.h"
#include "Components/WrapBoxSlot.h"
#include "Components/ScrollBox.h"
#include "Components/ScrollBoxSlot.h"
#include "Components/SizeBox.h"
#include "Components/SizeBoxSlot.h"
#include "Components/ScaleBox.h"
#include "Components/ScaleBoxSlot.h"
#include "Components/WidgetSwitcher.h"
#include "Components/WidgetSwitcherSlot.h"
#include "Components/BackgroundBlur.h"
#include "Components/BackgroundBlurSlot.h"
#include "Components/Button.h"
#include "Components/ButtonSlot.h"
#include "Components/Border.h"
#include "Components/BorderSlot.h"
#include "Components/Spacer.h"
#include "Components/TextBlock.h"
#include "Components/VerticalBox.h"
#include "Components/NamedSlotInterface.h"
#include "Misc/Guid.h"

using namespace ForgeMindBlueprintUtils;

namespace
{
	// ---- Machine-readable failure classes ------------------------------------
	//
	// Every refusal answers with a code as well as prose. The UMG IR layer used to
	// collapse all of them into PANEL_SLOT_MISMATCH, which reported a duplicate
	// widget name as if it were a layout error; the reason string is for humans, this
	// vocabulary is what the domain reports.
	const TCHAR* const CodeWidgetNotFound = TEXT("WIDGET_NOT_FOUND");
	const TCHAR* const CodeWidgetAlreadyExists = TEXT("WIDGET_ALREADY_EXISTS");
	const TCHAR* const CodeWidgetTypeMismatch = TEXT("WIDGET_TYPE_MISMATCH");
	const TCHAR* const CodeSlotMismatch = TEXT("PANEL_SLOT_MISMATCH");
	const TCHAR* const CodeSlotCapacity = TEXT("PANEL_SLOT_CAPACITY_EXCEEDED");
	const TCHAR* const CodeInvalidSlotAlign = TEXT("INVALID_SLOT_ALIGN");
	const TCHAR* const CodePropertyNotFound = TEXT("PROPERTY_NOT_FOUND");
	const TCHAR* const CodeInvalidValue = TEXT("INVALID_VALUE");

	void Fail(TSharedPtr<FJsonObject>& Result, const TCHAR* Flag, const TCHAR* Code, const FString& Reason)
	{
		Result->SetBoolField(Flag, false);
		Result->SetStringField(TEXT("code"), Code);
		Result->SetStringField(TEXT("reason"), Reason);
	}

	// ---- IR value readers -----------------------------------------------------

	bool ReadNumber(const TSharedPtr<FJsonValue>& Value, double& Out)
	{
		if (!Value.IsValid())
		{
			return false;
		}
		if (Value->Type == EJson::Number)
		{
			Out = Value->AsNumber();
			return true;
		}
		if (Value->Type == EJson::String)
		{
			return FDefaultValueHelper::ParseDouble(Value->AsString(), Out);
		}
		return false;
	}

	bool ReadBool(const TSharedPtr<FJsonValue>& Value, bool& Out)
	{
		if (!Value.IsValid())
		{
			return false;
		}
		if (Value->Type == EJson::Boolean)
		{
			Out = Value->AsBool();
			return true;
		}
		if (Value->Type == EJson::String)
		{
			// UE 5.0 has no FDefaultValueHelper::ParseBool (its Parse* set covers int, float,
			// double, vector, rotator, color), and FParse::Bool needs a match token rather than a bare
			// value. Spelling the two accepted words out keeps the same strictness: anything that is not
			// true or false is refused instead of silently reading as one.
			const FString Text = Value->AsString();
			if (Text.Equals(TEXT("true"), ESearchCase::IgnoreCase))
			{
				Out = true;
				return true;
			}
			if (Text.Equals(TEXT("false"), ESearchCase::IgnoreCase))
			{
				Out = false;
				return true;
			}
			return false;
		}
		if (Value->Type == EJson::Number)
		{
			Out = Value->AsNumber() != 0.0;
			return true;
		}
		return false;
	}

	const TSharedPtr<FJsonObject>* AsObject(const TSharedPtr<FJsonValue>& Value)
	{
		const TSharedPtr<FJsonObject>* Obj = nullptr;
		if (Value.IsValid() && Value->TryGetObject(Obj) && Obj != nullptr && Obj->IsValid())
		{
			return Obj;
		}
		return nullptr;
	}

	/** padding / offsets: {left,top,right,bottom}, a bare number, or {value}. */
	bool ParseMargin(const TSharedPtr<FJsonValue>& Value, FMargin& Out)
	{
		if (!Value.IsValid())
		{
			return false;
		}
		double Uniform = 0.0;
		if (ReadNumber(Value, Uniform))
		{
			Out = FMargin(static_cast<float>(Uniform));
			return true;
		}
		const TSharedPtr<FJsonObject>* Obj = AsObject(Value);
		if (Obj == nullptr)
		{
			return false;
		}
		double L = 0.0, T = 0.0, R = 0.0, B = 0.0;
		if (!ReadNumber((*Obj)->TryGetField(TEXT("left")), L)
			|| !ReadNumber((*Obj)->TryGetField(TEXT("top")), T)
			|| !ReadNumber((*Obj)->TryGetField(TEXT("right")), R)
			|| !ReadNumber((*Obj)->TryGetField(TEXT("bottom")), B))
		{
			return false;
		}
		Out = FMargin(static_cast<float>(L), static_cast<float>(T), static_cast<float>(R), static_cast<float>(B));
		return true;
	}

	/** alignment / nudge / position / size on a canvas slot: {x,y}. */
	bool ParseVector2(const TSharedPtr<FJsonValue>& Value, FVector2D& Out)
	{
		const TSharedPtr<FJsonObject>* Obj = AsObject(Value);
		if (Obj == nullptr)
		{
			return false;
		}
		double X = 0.0, Y = 0.0;
		if (!ReadNumber((*Obj)->TryGetField(TEXT("x")), X) || !ReadNumber((*Obj)->TryGetField(TEXT("y")), Y))
		{
			return false;
		}
		Out = FVector2D(X, Y);
		return true;
	}

	/**
	 * anchor: {min:{x,y}, max:{x,y}} - the IR shape from the UMG IR rules document, section 2.2 - onto the
	 * members FAnchors really declares, Minimum / Maximum. Passing the IR names through
	 * reflection would never match, which is why this is an explicit translation.
	 */
	bool ParseAnchors(const TSharedPtr<FJsonValue>& Value, FAnchors& Out)
	{
		const TSharedPtr<FJsonObject>* Obj = AsObject(Value);
		if (Obj == nullptr)
		{
			return false;
		}
		FVector2D Min(0.0, 0.0), Max(1.0, 1.0);
		const TSharedPtr<FJsonValue> MinValue = (*Obj)->TryGetField(TEXT("min"));
		const TSharedPtr<FJsonValue> MaxValue = (*Obj)->TryGetField(TEXT("max"));
		if (!MinValue.IsValid() || !MaxValue.IsValid())
		{
			return false;
		}
		if (!ParseVector2(MinValue, Min) || !ParseVector2(MaxValue, Max))
		{
			return false;
		}
		Out = FAnchors(Min.X, Min.Y, Max.X, Max.Y);
		return true;
	}

	/**
	 * Accepts the engine entry name (HAlign_Left), the display name (Left) and any
	 * casing of either, because all of those appear in authored IR. Anything else is
	 * refused so a typo cannot look applied (INVALID_SLOT_ALIGN).
	 */
	bool ParseHorizontalAlign(const TSharedPtr<FJsonValue>& Value, EHorizontalAlignment& Out)
	{
		if (!Value.IsValid() || Value->Type != EJson::String)
		{
			return false;
		}
		const FString Token = Value->AsString().TrimStartAndEnd();
		if (Token.Equals(TEXT("HAlign_Left"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("Left"), ESearchCase::IgnoreCase))
		{
			Out = HAlign_Left;
			return true;
		}
		if (Token.Equals(TEXT("HAlign_Center"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("Center"), ESearchCase::IgnoreCase))
		{
			Out = HAlign_Center;
			return true;
		}
		if (Token.Equals(TEXT("HAlign_Right"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("Right"), ESearchCase::IgnoreCase))
		{
			Out = HAlign_Right;
			return true;
		}
		if (Token.Equals(TEXT("HAlign_Fill"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("Fill"), ESearchCase::IgnoreCase))
		{
			Out = HAlign_Fill;
			return true;
		}
		return false;
	}

	bool ParseVerticalAlign(const TSharedPtr<FJsonValue>& Value, EVerticalAlignment& Out)
	{
		if (!Value.IsValid() || Value->Type != EJson::String)
		{
			return false;
		}
		const FString Token = Value->AsString().TrimStartAndEnd();
		if (Token.Equals(TEXT("VAlign_Top"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("Top"), ESearchCase::IgnoreCase))
		{
			Out = VAlign_Top;
			return true;
		}
		if (Token.Equals(TEXT("VAlign_Center"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("Center"), ESearchCase::IgnoreCase))
		{
			Out = VAlign_Center;
			return true;
		}
		if (Token.Equals(TEXT("VAlign_Bottom"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("Bottom"), ESearchCase::IgnoreCase))
		{
			Out = VAlign_Bottom;
			return true;
		}
		if (Token.Equals(TEXT("VAlign_Fill"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("Fill"), ESearchCase::IgnoreCase))
		{
			Out = VAlign_Fill;
			return true;
		}
		return false;
	}

	/** sizeRule: Automatic | Fill (ESlateSizeRule, SlateWrapperTypes.h L113). */
	bool ParseSizeRule(const TSharedPtr<FJsonValue>& Value, ESlateSizeRule::Type& Out)
	{
		if (!Value.IsValid() || Value->Type != EJson::String)
		{
			return false;
		}
		const FString Token = Value->AsString().TrimStartAndEnd();
		if (Token.Equals(TEXT("Automatic"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("ESlateSizeRule::Automatic"), ESearchCase::IgnoreCase))
		{
			Out = ESlateSizeRule::Automatic;
			return true;
		}
		if (Token.Equals(TEXT("Fill"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("ESlateSizeRule::Fill"), ESearchCase::IgnoreCase))
		{
			Out = ESlateSizeRule::Fill;
			return true;
		}
		return false;
	}

	// ---- Slot vocabulary ------------------------------------------------------

	/** Every key the slot vocabulary knows at all, in any panel. */
	const TSet<FString>& SlotVocabularyKeys()
	{
		static const TSet<FString> Keys = {
			TEXT("padding"), TEXT("hAlign"), TEXT("vAlign"), TEXT("align"),
			TEXT("zOrder"), TEXT("anchor"), TEXT("anchors"), TEXT("offsets"),
			TEXT("alignment"), TEXT("autoSize"), TEXT("bAutoSize"), TEXT("position"),
			TEXT("size"), TEXT("sizeRule"), TEXT("sizeValue"), TEXT("minimum"), TEXT("maximum"),
			TEXT("row"), TEXT("column"), TEXT("rowSpan"), TEXT("columnSpan"),
			TEXT("layer"), TEXT("nudge"),
			TEXT("bFillEmptySpace"), TEXT("fillEmptySpace"),
			TEXT("fillSpanWhenLessThan"), TEXT("bForceNewLine"), TEXT("forceNewLine"),
			TEXT("wrapSize"),
		};
		return Keys;
	}

	void ReportUnsupported(TArray<FString>& OutFailures, const FString& Key, const UClass* SlotClass)
	{
		if (SlotVocabularyKeys().Contains(Key))
		{
			// Real slot vocabulary, just not on this panel's slot class: that is the
			// coupling violation the UMG IR rules document section 8.4 asks to be reported.
			OutFailures.Add(FString::Printf(TEXT("%s: slot of %s has no attribute '%s' (slot attributes are coupled to the panel type)"),
				CodeSlotMismatch, *SlotClass->GetName(), *Key));
			return;
		}
		OutFailures.Add(FString::Printf(TEXT("%s: '%s' is not a slot attribute in the UMG IR vocabulary"),
			CodePropertyNotFound, *Key));
	}

	/**
	 * Reports every key the payload asks for that this slot class does not carry.
	 * Called last in each branch so nothing is dropped without a code attached.
	 */
	void ReportLeftovers(const UPanelSlot* Slot, const TSharedPtr<FJsonObject>& Props,
		const TSet<FString>& Supported, TArray<FString>& OutFailures)
	{
		for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Props->Values)
		{
			if (Supported.Contains(Pair.Key))
			{
				continue;
			}
			// A class-specific branch may already have named this key with a better hint
			// (wrapSize does, pointing at the panel attribute that really carries it);
			// reporting the same key twice only makes the output noisier.
			bool bAlreadyReported = false;
			for (const FString& Failure : OutFailures)
			{
				if (Failure.Contains(*Pair.Key))
				{
					bAlreadyReported = true;
					break;
				}
			}
			if (!bAlreadyReported)
			{
				ReportUnsupported(OutFailures, Pair.Key, Slot->GetClass());
			}
		}
	}

	/** padding, on every slot class except UUniformGridSlot (see the note there). */
	template <typename SlotType>
	void ApplyPaddingKey(SlotType* Slot, const TSharedPtr<FJsonObject>& Props, TArray<FString>& OutFailures)
	{
		const TSharedPtr<FJsonValue> Padding = Props->TryGetField(TEXT("padding"));
		if (!Padding.IsValid())
		{
			return;
		}
		FMargin Margin;
		if (ParseMargin(Padding, Margin))
		{
			Slot->SetPadding(Margin);
		}
		else
		{
			OutFailures.Add(FString::Printf(TEXT("%s: padding must be a number or {left,top,right,bottom}"), CodeInvalidValue));
		}
	}

	/**
	 * padding / hAlign / vAlign / align for one concrete slot class.
	 *
	 * Written as a template because the box, wrap, scroll, overlay and grid slots each declare these
	 * three setters on themselves - UPanelSlot has no SetPadding - so the calls have to be made on the
	 * concrete type, and UCanvasPanelSlot is the one slot class that must not come through here (it
	 * declares none of the three; ApplyCanvasAlignKeys handles it). The align decomposition lives here
	 * once: 5.0 has no EUMGLayoutType, so a horizontal word drives HorizontalAlignment, a vertical word
	 * drives VerticalAlignment, and Center / Fill address both.
	 */
	template <typename SlotType>
	void ApplyAlignmentKeys(SlotType* Slot, const TSharedPtr<FJsonObject>& Props, TArray<FString>& OutFailures)
	{
		if (const TSharedPtr<FJsonValue> H = Props->TryGetField(TEXT("hAlign")))
		{
			EHorizontalAlignment Value = HAlign_Fill;
			if (ParseHorizontalAlign(H, Value))
			{
				Slot->SetHorizontalAlignment(Value);
			}
			else
			{
				OutFailures.Add(FString::Printf(TEXT("%s: hAlign is outside Left/Center/Right/Fill"), CodeInvalidSlotAlign));
			}
		}
		if (const TSharedPtr<FJsonValue> V = Props->TryGetField(TEXT("vAlign")))
		{
			EVerticalAlignment Value = VAlign_Fill;
			if (ParseVerticalAlign(V, Value))
			{
				Slot->SetVerticalAlignment(Value);
			}
			else
			{
				OutFailures.Add(FString::Printf(TEXT("%s: vAlign is outside Top/Center/Bottom/Fill"), CodeInvalidSlotAlign));
			}
		}
		if (const TSharedPtr<FJsonValue> Align = Props->TryGetField(TEXT("align")))
		{
			const FString Token = Align->Type == EJson::String ? Align->AsString().TrimStartAndEnd() : FString();
			if (Token.Equals(TEXT("Left"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("HAlign_Left"), ESearchCase::IgnoreCase))
			{
				Slot->SetHorizontalAlignment(HAlign_Left);
			}
			else if (Token.Equals(TEXT("Right"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("HAlign_Right"), ESearchCase::IgnoreCase))
			{
				Slot->SetHorizontalAlignment(HAlign_Right);
			}
			else if (Token.Equals(TEXT("Top"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("VAlign_Top"), ESearchCase::IgnoreCase))
			{
				Slot->SetVerticalAlignment(VAlign_Top);
			}
			else if (Token.Equals(TEXT("Bottom"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("VAlign_Bottom"), ESearchCase::IgnoreCase))
			{
				Slot->SetVerticalAlignment(VAlign_Bottom);
			}
			else if (Token.Equals(TEXT("Center"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("HAlign_Center"), ESearchCase::IgnoreCase))
			{
				Slot->SetHorizontalAlignment(HAlign_Center);
				Slot->SetVerticalAlignment(VAlign_Center);
			}
			else if (Token.Equals(TEXT("Fill"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("HAlign_Fill"), ESearchCase::IgnoreCase))
			{
				Slot->SetHorizontalAlignment(HAlign_Fill);
				Slot->SetVerticalAlignment(VAlign_Fill);
			}
			else
			{
				OutFailures.Add(FString::Printf(TEXT("%s: align '%s' is outside Top/Bottom/Left/Right/Center/Fill"),
					CodeInvalidSlotAlign, *Token));
			}
		}
	}

	/**
	 * align / hAlign / vAlign / padding on a canvas slot.
	 *
	 * UCanvasPanelSlot declares none of SetPadding / SetHorizontalAlignment / SetVerticalAlignment, so
	 * the generic templates above cannot run on it, and the canvas model answers the same intent with
	 * other instruments: a child is placed by anchors plus an alignment vector running 0..1 on each
	 * axis, and its inner spacing is the offsets margin. Accordingly a direction word is decomposed
	 * onto SetAlignment (Left/Right onto X, Top/Bottom onto Y, Center onto both, the values the UMG
	 * designer itself writes into Align X / Align Y), while padding and the two axis-specific keys are
	 * refused by name with the canvas key that carries the intent. Rewriting padding into offsets was
	 * rejected on purpose: offsets already positions and sizes the child, so booking a margin into it
	 * would store the same spacing twice and make the two channels disagree about what the asset holds.
	 * Fill is refused too: filling a canvas cell is an anchor statement ((0,0)-(1,1)), not an alignment
	 * value, and there is no alignment vector that means it.
	 */
	void ApplyCanvasAlignKeys(UCanvasPanelSlot* Slot, const TSharedPtr<FJsonObject>& Props, TArray<FString>& OutFailures)
	{
		if (const TSharedPtr<FJsonValue> Align = Props->TryGetField(TEXT("align")))
		{
			const FString Token = Align->Type == EJson::String ? Align->AsString().TrimStartAndEnd() : FString();
			FVector2D Current = Slot->GetAlignment();
			if (Token.Equals(TEXT("Left"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("HAlign_Left"), ESearchCase::IgnoreCase))
			{
				Current.X = 0.0f;
			}
			else if (Token.Equals(TEXT("Right"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("HAlign_Right"), ESearchCase::IgnoreCase))
			{
				Current.X = 1.0f;
			}
			else if (Token.Equals(TEXT("Top"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("VAlign_Top"), ESearchCase::IgnoreCase))
			{
				Current.Y = 0.0f;
			}
			else if (Token.Equals(TEXT("Bottom"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("VAlign_Bottom"), ESearchCase::IgnoreCase))
			{
				Current.Y = 1.0f;
			}
			else if (Token.Equals(TEXT("Center"), ESearchCase::IgnoreCase) || Token.Equals(TEXT("HAlign_Center"), ESearchCase::IgnoreCase)
				|| Token.Equals(TEXT("VAlign_Center"), ESearchCase::IgnoreCase))
			{
				Current.X = 0.5f;
				Current.Y = 0.5f;
			}
			else if (Token.Equals(TEXT("Fill"), ESearchCase::IgnoreCase))
			{
				OutFailures.Add(FString::Printf(TEXT("%s: align 'Fill' has no canvas form - fill a canvas cell with anchors {min:{x:0,y:0},max:{x:1,y:1}} plus zero offsets"),
					CodeInvalidSlotAlign));
				return;
			}
			else
			{
				OutFailures.Add(FString::Printf(TEXT("%s: align '%s' is outside Top/Bottom/Left/Right/Center"),
					CodeInvalidSlotAlign, *Token));
				return;
			}
			Slot->SetAlignment(Current);
		}

		// Keys the canvas layer stores nowhere: named here so the caller gets the canvas-native
		// alternative instead of a silently empty slot (ReportLeftovers skips a key already named).
		// Written as three checks rather than a loop over a temporary container - MSVC reads a
		// braced TArray in the range-for initialiser as a declaration it cannot resolve (C2530/C2146),
		// and the table would have bought nothing here that three named conditions do not.
		if (Props->HasField(TEXT("padding")))
		{
			OutFailures.Add(FString::Printf(TEXT("%s: 'padding' is not a canvas slot attribute - a UCanvasPanelSlot carries offsets"), CodeSlotMismatch));
		}
		if (Props->HasField(TEXT("hAlign")))
		{
			OutFailures.Add(FString::Printf(TEXT("%s: 'hAlign' is not a canvas slot attribute - a UCanvasPanelSlot carries alignment {x,y}"), CodeSlotMismatch));
		}
		if (Props->HasField(TEXT("vAlign")))
		{
			OutFailures.Add(FString::Printf(TEXT("%s: 'vAlign' is not a canvas slot attribute - a UCanvasPanelSlot carries alignment {x,y}"), CodeSlotMismatch));
		}
	}

	/** sizeRule + sizeValue onto FSlateChildSize (the two box slots only). */
	template <typename SlotType>
	void ApplyBoxSizeKeys(SlotType* Slot, const TSharedPtr<FJsonObject>& Props, TArray<FString>& OutFailures)
	{
		const TSharedPtr<FJsonValue> Rule = Props->TryGetField(TEXT("sizeRule"));
		const TSharedPtr<FJsonValue> SizeValue = Props->TryGetField(TEXT("sizeValue"));
		if (!Rule.IsValid() && !SizeValue.IsValid())
		{
			return;
		}
		if (!Rule.IsValid() || !SizeValue.IsValid())
		{
			// FSlateChildSize is written whole, and the slot class keeps the current value
			// private, so a half request cannot be merged with what is already there.
			// Asking for the pair is also what the DSL emits for fill / FillX / FillY.
			OutFailures.Add(FString::Printf(TEXT("%s: a box slot size is authored as the pair sizeRule + sizeValue"), CodeInvalidValue));
			return;
		}
		FSlateChildSize Size;
		{
			ESlateSizeRule::Type ParsedRule = ESlateSizeRule::Automatic;
			if (ParseSizeRule(Rule, ParsedRule))
			{
				Size.SizeRule = ParsedRule;
			}
			else
			{
				OutFailures.Add(FString::Printf(TEXT("%s: sizeRule must be Automatic or Fill"), CodeInvalidSlotAlign));
				return;
			}
			double Number = 0.0;
			if (ReadNumber(SizeValue, Number))
			{
				Size.Value = static_cast<float>(Number);
			}
			else
			{
				OutFailures.Add(FString::Printf(TEXT("%s: sizeValue must be a number"), CodeInvalidValue));
				return;
			}
		}
		Slot->SetSize(Size);
	}

	void ApplyCanvasKeys(UCanvasPanelSlot* Slot, const TSharedPtr<FJsonObject>& Props, TArray<FString>& OutFailures)
	{
		if (const TSharedPtr<FJsonValue> Anchor = Props->TryGetField(TEXT("anchor")))
		{
			FAnchors Parsed;
			if (ParseAnchors(Anchor, Parsed))
			{
				Slot->SetAnchors(Parsed);
			}
			else
			{
				OutFailures.Add(FString::Printf(TEXT("%s: anchor must be {min:{x,y},max:{x,y}}"), CodeInvalidValue));
			}
		}
		if (const TSharedPtr<FJsonValue> Anchors = Props->TryGetField(TEXT("anchors")))
		{
			FAnchors Parsed;
			if (ParseAnchors(Anchors, Parsed))
			{
				Slot->SetAnchors(Parsed);
			}
			else
			{
				// Same contract as the singular "anchor" above: a malformed anchors object
				// is reported, never silently skipped - a skipped write is how an IR ends up
				// looking applied while the layout never changed.
				OutFailures.Add(FString::Printf(TEXT("%s: anchors must be {min:{x,y},max:{x,y}}"), CodeInvalidValue));
			}
		}
		if (const TSharedPtr<FJsonValue> Minimum = Props->TryGetField(TEXT("minimum")))
		{
			FVector2D Vec;
			if (ParseVector2(Minimum, Vec))
			{
				Slot->SetMinimum(Vec);
			}
		}
		if (const TSharedPtr<FJsonValue> Maximum = Props->TryGetField(TEXT("maximum")))
		{
			FVector2D Vec;
			if (ParseVector2(Maximum, Vec))
			{
				Slot->SetMaximum(Vec);
			}
		}
		if (const TSharedPtr<FJsonValue> Offsets = Props->TryGetField(TEXT("offsets")))
		{
			FMargin Margin;
			if (ParseMargin(Offsets, Margin))
			{
				Slot->SetOffsets(Margin);
			}
		}
		if (const TSharedPtr<FJsonValue> Alignment = Props->TryGetField(TEXT("alignment")))
		{
			FVector2D Vec;
			if (ParseVector2(Alignment, Vec))
			{
				Slot->SetAlignment(Vec);
			}
		}
		if (const TSharedPtr<FJsonValue> Position = Props->TryGetField(TEXT("position")))
		{
			FVector2D Vec;
			if (ParseVector2(Position, Vec))
			{
				Slot->SetPosition(Vec);
			}
		}
		if (const TSharedPtr<FJsonValue> Size = Props->TryGetField(TEXT("size")))
		{
			FVector2D Vec;
			if (ParseVector2(Size, Vec))
			{
				// On a canvas slot "size" is the desired FVector2D; on a box slot the same
				// word means FSlateChildSize. Shapes are not interchangeable, so a value
				// neither reading accepts is reported instead of guessed.
				Slot->SetSize(Vec);
			}
			else
			{
				OutFailures.Add(FString::Printf(TEXT("%s: size on a canvas slot must be {x,y}"), CodeInvalidValue));
			}
		}
		for (const TCHAR* Key : { TEXT("autoSize"), TEXT("bAutoSize") })
		{
			if (const TSharedPtr<FJsonValue> AutoSize = Props->TryGetField(Key))
			{
				bool bValue = false;
				if (ReadBool(AutoSize, bValue))
				{
					Slot->SetAutoSize(bValue);
				}
			}
		}
		if (const TSharedPtr<FJsonValue> ZOrder = Props->TryGetField(TEXT("zOrder")))
		{
			double Number = 0.0;
			if (ReadNumber(ZOrder, Number))
			{
				Slot->SetZOrder(static_cast<int32>(Number));
			}
		}
	}

	void ApplyGridKeys(UGridSlot* Slot, const TSharedPtr<FJsonObject>& Props, TArray<FString>& OutFailures)
	{
		int32 Number = 0;
		if (const TSharedPtr<FJsonValue> Row = Props->TryGetField(TEXT("row")))
		{
			double Value = 0.0;
			if (ReadNumber(Row, Value)) { Slot->SetRow(static_cast<int32>(Value)); }
		}
		if (const TSharedPtr<FJsonValue> Column = Props->TryGetField(TEXT("column")))
		{
			double Value = 0.0;
			if (ReadNumber(Column, Value)) { Slot->SetColumn(static_cast<int32>(Value)); }
		}
		if (const TSharedPtr<FJsonValue> Span = Props->TryGetField(TEXT("rowSpan")))
		{
			double Value = 0.0;
			if (ReadNumber(Span, Value)) { Slot->SetRowSpan(static_cast<int32>(Value)); }
		}
		if (const TSharedPtr<FJsonValue> Span = Props->TryGetField(TEXT("columnSpan")))
		{
			double Value = 0.0;
			if (ReadNumber(Span, Value)) { Slot->SetColumnSpan(static_cast<int32>(Value)); }
		}
		if (const TSharedPtr<FJsonValue> Layer = Props->TryGetField(TEXT("layer")))
		{
			double Value = 0.0;
			if (ReadNumber(Layer, Value)) { Slot->SetLayer(static_cast<int32>(Value)); }
		}
		if (const TSharedPtr<FJsonValue> Nudge = Props->TryGetField(TEXT("nudge")))
		{
			FVector2D Vec;
			if (ParseVector2(Nudge, Vec)) { Slot->SetNudge(Vec); }
		}
		Number = 0;
	}

	void ApplyWrapKeys(UWrapBoxSlot* Slot, const TSharedPtr<FJsonObject>& Props, TArray<FString>& OutFailures)
	{
		for (const TCHAR* Key : { TEXT("bFillEmptySpace"), TEXT("fillEmptySpace") })
		{
			if (const TSharedPtr<FJsonValue> Fill = Props->TryGetField(Key))
			{
				bool bValue = false;
				if (ReadBool(Fill, bValue)) { Slot->SetFillEmptySpace(bValue); }
			}
		}
		if (const TSharedPtr<FJsonValue> Span = Props->TryGetField(TEXT("fillSpanWhenLessThan")))
		{
			double Value = 0.0;
			if (ReadNumber(Span, Value)) { Slot->SetFillSpanWhenLessThan(static_cast<float>(Value)); }
		}
		for (const TCHAR* Key : { TEXT("bForceNewLine"), TEXT("forceNewLine") })
		{
			if (const TSharedPtr<FJsonValue> NewLine = Props->TryGetField(Key))
			{
				bool bValue = false;
				if (ReadBool(NewLine, bValue)) { Slot->SetNewLine(bValue); }
			}
		}
		// The slot-level "wrapSize" the IR table lists has no engine counterpart: wrap
		// width is a WrapBox panel attribute (WrapWidth), so the request must be named
		// rather than eaten.
		if (Props->HasField(TEXT("wrapSize")))
		{
			OutFailures.Add(FString::Printf(TEXT("%s: 'wrapSize' is not a WrapBoxSlot member; set wrapWidth on the WrapBox widget instead"),
				CodeSlotMismatch));
		}
	}

	// ---- Reflection readers (the write side above uses typed setters) ---------
	//
	// Only UCanvasPanelSlot publishes getters; the other slot classes keep their members
	// private or expose setters alone, so the read side goes through the UPROPERTYs. That
	// also keeps one contract: every key written here is readable with the same shape.

	TSharedPtr<FJsonValue> JsonFromProperty(const FProperty* Property, const void* Data);

	TSharedPtr<FJsonValue> JsonFromStruct(const FStructProperty* Property, const void* Data)
	{
		const UScriptStruct* Struct = Property->Struct;
		if (Struct == nullptr)
		{
			return nullptr;
		}
		const FName StructName = Struct->GetFName();

		if (StructName == TEXT("Vector2D"))
		{
			const FVector2D* Vec = static_cast<const FVector2D*>(Data);
			TSharedRef<FJsonObject> Out = MakeShared<FJsonObject>();
			Out->SetNumberField(TEXT("x"), Vec->X);
			Out->SetNumberField(TEXT("y"), Vec->Y);
			return MakeShared<FJsonValueObject>(Out);
		}
		if (StructName == TEXT("Margin"))
		{
			const FMargin* Margin = static_cast<const FMargin*>(Data);
			TSharedRef<FJsonObject> Out = MakeShared<FJsonObject>();
			Out->SetNumberField(TEXT("left"), Margin->Left);
			Out->SetNumberField(TEXT("top"), Margin->Top);
			Out->SetNumberField(TEXT("right"), Margin->Right);
			Out->SetNumberField(TEXT("bottom"), Margin->Bottom);
			return MakeShared<FJsonValueObject>(Out);
		}
		if (StructName == TEXT("Anchors"))
		{
			const FAnchors* Anchors = static_cast<const FAnchors*>(Data);
			TSharedRef<FJsonObject> Min = MakeShared<FJsonObject>();
			Min->SetNumberField(TEXT("x"), Anchors->Minimum.X);
			Min->SetNumberField(TEXT("y"), Anchors->Minimum.Y);
			TSharedRef<FJsonObject> Max = MakeShared<FJsonObject>();
			Max->SetNumberField(TEXT("x"), Anchors->Maximum.X);
			Max->SetNumberField(TEXT("y"), Anchors->Maximum.Y);
			TSharedRef<FJsonObject> Out = MakeShared<FJsonObject>();
			Out->SetObjectField(TEXT("min"), Min);
			Out->SetObjectField(TEXT("max"), Max);
			return MakeShared<FJsonValueObject>(Out);
		}
		if (StructName == TEXT("SlateChildSize"))
		{
			// Flattened into the two IR keys the writer consumes (sizeRule / sizeValue).
			TSharedPtr<FJsonValue> Rule;
			TSharedPtr<FJsonValue> Value;
			for (TFieldIterator<FProperty> It(Struct); It; ++It)
			{
				const FProperty* Member = *It;
				const void* MemberData = Member->ContainerPtrToValuePtr<void>(Data);
				if (Member->GetFName() == TEXT("SizeRule"))
				{
					Rule = JsonFromProperty(Member, MemberData);
				}
				else if (Member->GetFName() == TEXT("Value"))
				{
					Value = JsonFromProperty(Member, MemberData);
				}
			}
			TSharedRef<FJsonObject> Out = MakeShared<FJsonObject>();
			Out->SetField(TEXT("rule"), Rule);
			Out->SetField(TEXT("value"), Value);
			return MakeShared<FJsonValueObject>(Out);
		}

		TSharedRef<FJsonObject> Out = MakeShared<FJsonObject>();
		for (TFieldIterator<FProperty> It(Struct); It; ++It)
		{
			const FProperty* Member = *It;
			const TSharedPtr<FJsonValue> MemberValue = JsonFromProperty(Member, Member->ContainerPtrToValuePtr<void>(Data));
			if (MemberValue.IsValid())
			{
				FString Key = Member->GetName();
				if (!Key.IsEmpty())
				{
					Key[0] = FChar::ToLower(Key[0]);
				}
				Out->SetField(Key, MemberValue);
			}
		}
		// Both arms have to share a type: MakeShared yields a TSharedRef while nullptr is a
		// nullptr_t, and 5.0's ternary will not reconcile them (C2446).
		return Out->Values.Num() > 0 ? MakeShared<FJsonValueObject>(Out) : TSharedPtr<FJsonValue>();
	}

	TSharedPtr<FJsonValue> JsonFromProperty(const FProperty* Property, const void* Data)
	{
		if (Property == nullptr || Data == nullptr)
		{
			return nullptr;
		}
		if (const FBoolProperty* Bool = CastField<FBoolProperty>(Property))
		{
			return MakeShared<FJsonValueBoolean>(Bool->GetPropertyValue(Data));
		}
		if (const FFloatProperty* Float = CastField<FFloatProperty>(Property))
		{
			return MakeShared<FJsonValueNumber>(Float->GetPropertyValue(Data));
		}
		if (const FDoubleProperty* Double = CastField<FDoubleProperty>(Property))
		{
			return MakeShared<FJsonValueNumber>(Double->GetPropertyValue(Data));
		}
		if (const FIntProperty* Int = CastField<FIntProperty>(Property))
		{
			return MakeShared<FJsonValueNumber>(Int->GetPropertyValue(Data));
		}
		if (const FByteProperty* Byte = CastField<FByteProperty>(Property))
		{
			// 5.0's names are GetIntPropertyEnum / GetSignedIntPropertyValue / GetUnsignedIntPropertyValue:
			// FByteProperty derives from TProperty_Numeric<uint8> and declares none of the
			// GetIntValue / GetUnsignedIntValue spellings. GetIntPropertyEnum() is also the accessor the
			// base class documents for the enum association, so it is used instead of the member itself.
			if (UEnum* ByteEnum = Byte->GetIntPropertyEnum())
			{
				// HAlign_Left -> Left, ESlateSizeRule::Fill -> Fill: the IR vocabulary carries
				// the short token, the engine stores the prefixed entry name.
				const FString Name = ByteEnum->GetNameStringByValue(Byte->GetSignedIntPropertyValue(Data));
				FString Shortened = Name;
				Shortened.RemoveFromStart(TEXT("ESlateSizeRule::"));
				if (Shortened.StartsWith(TEXT("HAlign_")))
				{
					Shortened = Shortened.RightChop(7);
				}
				if (Shortened.StartsWith(TEXT("VAlign_")))
				{
					Shortened = Shortened.RightChop(7);
				}
				return MakeShared<FJsonValueString>(Shortened);
			}
			return MakeShared<FJsonValueNumber>(static_cast<double>(Byte->GetUnsignedIntPropertyValue(Data)));
		}
		if (const FEnumProperty* Enum = CastField<FEnumProperty>(Property))
		{
			if (Enum->GetEnum() != nullptr && Enum->GetUnderlyingProperty() != nullptr)
			{
				const int64 Raw = Enum->GetUnderlyingProperty()->GetSignedIntPropertyValue(Data);
				return MakeShared<FJsonValueString>(Enum->GetEnum()->GetNameStringByValue(Raw));
			}
			return nullptr;
		}
		if (const FStructProperty* Struct = CastField<FStructProperty>(Property))
		{
			return JsonFromStruct(Struct, Data);
		}
		if (const FNameProperty* Name = CastField<FNameProperty>(Property))
		{
			return MakeShared<FJsonValueString>(Name->GetPropertyValue(Data).ToString());
		}
		return nullptr;
	}

	/** Reads one IR slot key off a slot object; nullptr when the class has no such member. */
	TSharedPtr<FJsonValue> ReadSlotKey(const UPanelSlot* Slot, const TCHAR* MemberName)
	{
		FProperty* Property = nullptr;
		for (TFieldIterator<FProperty> It(Slot->GetClass(), EFieldIteratorFlags::IncludeSuper); It; ++It)
		{
			if ((*It)->GetName().Equals(MemberName, ESearchCase::IgnoreCase))
			{
				Property = *It;
				break;
			}
		}
		if (Property == nullptr)
		{
			return nullptr;
		}
		return JsonFromProperty(Property, Property->ContainerPtrToValuePtr<void>(Slot));
	}

	/**
	 * Reads back the layout keys. HorizontalAlignment / VerticalAlignment / Padding are
	 * members of every slot class in this domain, so one implementation covers them all;
	 * the "align" the caller wrote comes back as the two components it was decomposed to,
	 * which is the honest shape for 5.0 (there is no single engine attribute for it).
	 */
	void ReadLayoutKeys(const UPanelSlot* Slot, TSharedRef<FJsonObject>& Out)
	{
		if (const TSharedPtr<FJsonValue> H = ReadSlotKey(Slot, TEXT("HorizontalAlignment")))
		{
			Out->SetField(TEXT("hAlign"), H);
		}
		if (const TSharedPtr<FJsonValue> V = ReadSlotKey(Slot, TEXT("VerticalAlignment")))
		{
			Out->SetField(TEXT("vAlign"), V);
		}
		if (const TSharedPtr<FJsonValue> Padding = ReadSlotKey(Slot, TEXT("Padding")))
		{
			Out->SetField(TEXT("padding"), Padding);
		}
	}

	// ---- Widget helpers shared by the commands --------------------------------

	/**
	 * Resolve a UWidget subclass by short name or full path. Accepts the forms the IR
	 * and the designer use: "TextBlock", "UTextBlock", "/Script/UMG.TextBlock", a generated-class
	 * object path ("/Game/Folder/WBP_x.WBP_x_C"), and the asset path of another widget blueprint
	 * ("/Game/Folder/WBP_x") - which names that blueprint's generated class, the same rule the
	 * property writer already applies in ResolveObjectReference.
	 * <para>The asset-path form is what a WidgetBlueprintReference node needs: embedding one widget
	 * blueprint in another is stated in the IR as the referenced asset's path. Before this, only
	 * LoadObject&lt;UClass&gt; was tried, so the path resolved to nothing and the node was refused as
	 * "not a valid widget class" - no channel could place a reference, and the engine added a
	 * misleading "failed to find object Class" warning while doing it (observed on Umg_SubRef_A).</para>
	 */
	UClass* ResolveWidgetClass(const FString& ClassName)
	{
		if (ClassName.StartsWith(TEXT("/Script/")))
		{
			UClass* Found = LoadObject<UClass>(nullptr, *ClassName);
			if (Found != nullptr && Found->IsChildOf(UWidget::StaticClass()))
			{
				return Found;
			}
		}
		else if (ClassName.StartsWith(TEXT("/")))
		{
			// An object or asset path. Loaded as a plain object rather than as a class so that a widget
			// blueprint asset is found at all; a generated-class path still yields a UClass.
			FString ObjectPath = ClassName;
			if (!ObjectPath.Contains(TEXT(".")))
			{
				ObjectPath = FString::Printf(TEXT("%s.%s"), *ObjectPath, *FPaths::GetCleanFilename(ClassName));
			}

			if (UObject* Loaded = StaticLoadObject(UObject::StaticClass(), nullptr, *ObjectPath))
			{
				UClass* Candidate = Cast<UClass>(Loaded);
				if (Candidate == nullptr)
				{
					if (const UBlueprint* Blueprint = Cast<UBlueprint>(Loaded))
					{
						Candidate = Blueprint->GeneratedClass;
					}
				}
				if (Candidate != nullptr && Candidate->IsChildOf(UWidget::StaticClass()))
				{
					return Candidate;
				}
			}
		}

		UClass* Found = ForgeMindFindFirstObject<UClass>(*ClassName);
		if (Found != nullptr && Found->IsChildOf(UWidget::StaticClass()))
		{
			return Found;
		}

		const FString Prefixed = TEXT("U") + ClassName;
		Found = ForgeMindFindFirstObject<UClass>(*Prefixed);
		if (Found != nullptr && Found->IsChildOf(UWidget::StaticClass()))
		{
			return Found;
		}

		return nullptr;
	}

	/** Flat identity entry; the layout detail rides next to it in list_widget_children. */
	TSharedRef<FJsonObject> WidgetToJson(UWidget* Widget)
	{
		TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
		Entry->SetStringField(TEXT("name"), Widget->GetFName().ToString());
		Entry->SetStringField(TEXT("class"), Widget->GetClass()->GetName());
		Entry->SetNumberField(TEXT("childCount"),
			Widget->IsA<UPanelWidget>() ? static_cast<UPanelWidget*>(Widget)->GetChildrenCount() : 0);
		return Entry;
	}

	/** Key sets per slot class, so ReportLeftovers can tell "not here" from "not anywhere". */
	const TSet<FString>& CanvasSlotKeys()
	{
		static const TSet<FString> Keys = {
			TEXT("padding"), TEXT("hAlign"), TEXT("vAlign"), TEXT("align"),
			TEXT("anchor"), TEXT("anchors"), TEXT("minimum"), TEXT("maximum"),
			TEXT("offsets"), TEXT("alignment"), TEXT("position"), TEXT("size"),
			TEXT("autoSize"), TEXT("bAutoSize"), TEXT("zOrder") };
		return Keys;
	}

	const TSet<FString>& BoxSlotKeys()
	{
		static const TSet<FString> Keys = {
			TEXT("padding"), TEXT("hAlign"), TEXT("vAlign"), TEXT("align"),
			TEXT("sizeRule"), TEXT("sizeValue") };
		return Keys;
	}

	const TSet<FString>& GridSlotKeys()
	{
		static const TSet<FString> Keys = {
			TEXT("padding"), TEXT("hAlign"), TEXT("vAlign"), TEXT("align"),
			TEXT("row"), TEXT("column"), TEXT("rowSpan"), TEXT("columnSpan"),
			TEXT("layer"), TEXT("nudge") };
		return Keys;
	}

	const TSet<FString>& WrapSlotKeys()
	{
		static const TSet<FString> Keys = {
			TEXT("padding"), TEXT("hAlign"), TEXT("vAlign"), TEXT("align"),
			TEXT("bFillEmptySpace"), TEXT("fillEmptySpace"), TEXT("fillSpanWhenLessThan"),
			TEXT("bForceNewLine"), TEXT("forceNewLine") };
		return Keys;
	}

	const TSet<FString>& PlainSlotKeys()
	{
		// Overlay, ScrollBox, Button, SizeBox, ScaleBox, WidgetSwitcher, BackgroundBlur,
		// Border, WindowTitleBarArea: padding plus the two alignments and their shorthand.
		static const TSet<FString> Keys = { TEXT("padding"), TEXT("hAlign"), TEXT("vAlign"), TEXT("align") };
		return Keys;
	}

	const TSet<FString>& UniformGridSlotKeys()
	{
		// Deliberately no padding: UUniformGridSlot declares none, while the IR table lists
		// it - so the key must reach ReportLeftovers and be named, not applied.
		static const TSet<FString> Keys = { TEXT("hAlign"), TEXT("vAlign"), TEXT("align"), TEXT("row"), TEXT("column") };
		return Keys;
	}
}

namespace ForgeMindBlueprintUtils
{
	// Object and class references are resolved by asset path, never imported as text. ImportText
	// answers success for a bare package path while storing the UBlueprint asset where a UClass
	// belongs (FClassProperty::ImportText_Internal skips its metaclass check when the loaded object
	// is not a UClass at all), and the JSON converter silently drops array elements it cannot
	// convert - both observed on Umg_List2_A: EntryWidgetClass read back empty and ListItems held
	// zero of three references while every write reported set=true. Every reference is therefore
	// loaded and checked here, and a path that does not resolve refuses the write.
	UObject* ResolveObjectReference(const FString& Reference, const FProperty* ReferenceProperty, FString& OutReason)
	{
		FString ObjectPath = Reference;
		int32 DotIndex = INDEX_NONE;
		if (!ObjectPath.FindChar(TEXT('.'), DotIndex))
		{
			ObjectPath = FString::Printf(TEXT("%s.%s"), *ObjectPath, *FPaths::GetCleanFilename(ObjectPath));
		}
		UObject* Loaded = StaticLoadObject(UObject::StaticClass(), nullptr, *ObjectPath);
		if (Loaded == nullptr)
		{
			OutReason = FString::Printf(TEXT("reference '%s' does not resolve to an asset"), *Reference);
			return nullptr;
		}
		if (const FClassProperty* ClassProperty = CastField<FClassProperty>(ReferenceProperty))
		{
			UClass* ReferencedClass = Cast<UClass>(Loaded);
			if (ReferencedClass == nullptr)
			{
				// A class reference authored as the blueprint's asset path means its generated class.
				if (const UBlueprint* Blueprint = Cast<UBlueprint>(Loaded))
				{
					ReferencedClass = Blueprint->GeneratedClass;
				}
			}
			if (ReferencedClass == nullptr)
			{
				OutReason = FString::Printf(TEXT("reference '%s' is not a class and carries no generated class (compile the blueprint first)"), *Reference);
				return nullptr;
			}
			if (ClassProperty->MetaClass != nullptr && !ReferencedClass->IsChildOf(ClassProperty->MetaClass))
			{
				OutReason = FString::Printf(TEXT("class '%s' is not a subclass of %s"), *ReferencedClass->GetName(), *ClassProperty->MetaClass->GetName());
				return nullptr;
			}
			// A class property may carry the engine's own MustImplement metadata - e.g.
			// UListViewBase::EntryWidgetClass is declared `meta=(MustImplement=UserListEntry)`
			// (ListViewBase.h:698). The compiler enforces that constraint later, so a write that
			// stores a non-compliant class only fails at compile time, leaving an unpersistable
			// asset behind. Check the same metadata here, at write time, so the refusal is an
			// answer to the command instead of an error on save.
			const FString MustImplement = ClassProperty->GetMetaData(TEXT("MustImplement"));
			if (!MustImplement.IsEmpty())
			{
				UClass* RequiredInterface = FindObject<UClass>(ANY_PACKAGE, *MustImplement);
				if (RequiredInterface == nullptr)
					RequiredInterface = FindObject<UClass>(ANY_PACKAGE, *FString::Printf(TEXT("I%s"), *MustImplement));
				if (RequiredInterface != nullptr && RequiredInterface->IsChildOf(UInterface::StaticClass())
					&& !ReferencedClass->ImplementsInterface(RequiredInterface))
				{
					OutReason = FString::Printf(TEXT("class '%s' does not implement '%s' required by property '%s'"),
						*ReferencedClass->GetName(), *MustImplement,
						ReferenceProperty != nullptr ? *ReferenceProperty->GetName() : TEXT("class reference"));
					return nullptr;
				}
			}
			return ReferencedClass;
		}
		return Loaded;
	}

	/**
	 * The brush Details panel refuses a material whose base material is not in the UI domain
	 * ("This material does not use the UI material domain", SlateBrushCustomization.cpp:1150).
	 * A brush write through the bridge must report the same refusal instead of silently
	 * storing a material Slate cannot render.
	 */
	bool IsNonUiMaterial(UObject* Object, FString& OutReason)
	{
		UMaterialInterface* Material = Cast<UMaterialInterface>(Object);
		if (Material == nullptr)
		{
			return false;
		}
		const UMaterial* BaseMaterial = Material->GetBaseMaterial();
		if (BaseMaterial == nullptr || BaseMaterial->IsUIMaterial())
		{
			return false;
		}
		OutReason = TEXT("This material does not use the UI material domain");
		return true;
	}

	/**
	 * Object references nested in a struct object never reach the reference branch below:
	 * FJsonObjectConverter feeds a bare path to FObjectProperty::ImportText, which resolves
	 * "/Game/.../Texture" to the UPackage instead of the texture (measured on Umg_Image1_B:
	 * brush.ResourceObject read back Package'...' while the step channel stored Texture2D'...').
	 * Resolve every nested reference through the same loader and write back a class-qualified
	 * path that ImportText cannot misread.
	 */
	bool ResolveNestedObjectReferences(const TSharedPtr<FJsonValue>& Value, const UStruct* Struct, FString& OutReason)
	{
		if (!Value.IsValid() || Struct == nullptr)
		{
			return true;
		}
		if (Value->Type == EJson::Array)
		{
			for (const TSharedPtr<FJsonValue>& Element : Value->AsArray())
			{
				if (!ResolveNestedObjectReferences(Element, Struct, OutReason))
				{
					return false;
				}
			}
			return true;
		}
		if (Value->Type != EJson::Object)
		{
			return true;
		}

		const TSharedPtr<FJsonObject> Object = Value->AsObject();
		TArray<TPair<FString, FString>> StringReplacements;
		TArray<TPair<FString, TArray<TSharedPtr<FJsonValue>>>> ArrayReplacements;
		for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Object->Values)
		{
			FProperty* Field = nullptr;
			for (TFieldIterator<FProperty> It(Struct, EFieldIteratorFlags::IncludeSuper); It; ++It)
			{
				const FString AuthoredName = Struct->GetAuthoredNameForField(*It);
				if (AuthoredName.Equals(Pair.Key, ESearchCase::IgnoreCase)
					|| (*It)->GetName().Equals(Pair.Key, ESearchCase::IgnoreCase))
				{
					Field = *It;
					break;
				}
			}
			if (Field == nullptr || !Pair.Value.IsValid())
			{
				continue;
			}

			if (const FObjectPropertyBase* ObjectField = CastField<FObjectPropertyBase>(Field))
			{
				if (Pair.Value->Type == EJson::String && !Pair.Value->AsString().Contains(TEXT("'")))
				{
					FString Reason;
					UObject* Loaded = ResolveObjectReference(Pair.Value->AsString(), ObjectField, Reason);
					if (Loaded == nullptr)
					{
						// A nested reference that does not resolve is what FObjectProperty::ImportText
						// already imports as None. Keep that engine result instead of failing the
						// whole struct write (baseline Umg_Throb1_A/B: ResourceObject=None).
						StringReplacements.Add(TPair<FString, FString>(Pair.Key, TEXT("None")));
						continue;
					}
					if (IsNonUiMaterial(Loaded, OutReason))
					{
						return false;
					}
					StringReplacements.Add(TPair<FString, FString>(Pair.Key,
						FString::Printf(TEXT("%s'%s'"), *Loaded->GetClass()->GetName(), *Loaded->GetPathName())));
				}
				continue;
			}
			if (const FStructProperty* ChildStruct = CastField<FStructProperty>(Field))
			{
				if (!ResolveNestedObjectReferences(Pair.Value, ChildStruct->Struct, OutReason))
				{
					return false;
				}
				continue;
			}
			if (const FArrayProperty* ArrayField = CastField<FArrayProperty>(Field))
			{
				const FObjectPropertyBase* ElementObject = CastField<FObjectPropertyBase>(ArrayField->Inner);
				const FStructProperty* ElementStruct = CastField<FStructProperty>(ArrayField->Inner);
				if (ElementObject != nullptr && Pair.Value->Type == EJson::Array)
				{
					TArray<TSharedPtr<FJsonValue>> Resolved;
					for (const TSharedPtr<FJsonValue>& Element : Pair.Value->AsArray())
					{
						if (Element->Type != EJson::String)
						{
							continue;
						}
						FString Reason;
						UObject* Loaded = ResolveObjectReference(Element->AsString(), ElementObject, Reason);
						if (Loaded == nullptr)
						{
							Resolved.Add(MakeShared<FJsonValueString>(TEXT("None")));
							continue;
						}
						if (IsNonUiMaterial(Loaded, OutReason))
						{
							return false;
						}
						Resolved.Add(MakeShared<FJsonValueString>(
							FString::Printf(TEXT("%s'%s'"), *Loaded->GetClass()->GetName(), *Loaded->GetPathName())));
					}
					ArrayReplacements.Add(TPair<FString, TArray<TSharedPtr<FJsonValue>>>(Pair.Key, Resolved));
				}
				else if (ElementStruct != nullptr)
				{
					if (!ResolveNestedObjectReferences(Pair.Value, ElementStruct->Struct, OutReason))
					{
						return false;
					}
				}
			}
		}
		for (const TPair<FString, FString>& Replacement : StringReplacements)
		{
			Object->SetStringField(Replacement.Key, Replacement.Value);
		}
		for (const TPair<FString, TArray<TSharedPtr<FJsonValue>>>& Replacement : ArrayReplacements)
		{
			Object->SetArrayField(Replacement.Key, Replacement.Value);
		}
		return true;
	}

	/**
	 * The step channel authors a whole struct as ImportText, e.g.
	 * "(ResourceObject=/Game/.../Texture,DrawAs=Border)". FObjectProperty::ImportText can resolve
	 * a bare asset path to the UPackage when the asset itself is not loaded yet, so normalize each
	 * object-reference token through the same loader the JSON path uses before importing the struct.
	 */
	bool CanonicalizeStructImportText(const FString& Text, const UStruct* Struct,
		const FString& PropertyName, const FString& TargetClassName,
		FString& OutText, FString& OutReason)
	{
		FString Result = Text;
		OutText = Text;
		if (Struct == nullptr)
		{
			return true;
		}

		for (TFieldIterator<FProperty> It(Struct, EFieldIteratorFlags::IncludeSuper); It; ++It)
		{
			const FObjectPropertyBase* ObjectField = CastField<FObjectPropertyBase>(*It);
			UEnum* Enum = nullptr;
			if (const FEnumProperty* EnumField = CastField<FEnumProperty>(*It))
			{
				Enum = EnumField->GetEnum();
			}
			else if (const FByteProperty* ByteField = CastField<FByteProperty>(*It))
			{
				// TEnumAsByte<ESlateBrushDrawType::Type> is a byte property carrying a UEnum.
				Enum = ByteField->Enum;
			}
			if (ObjectField == nullptr && Enum == nullptr)
			{
				continue;
			}
			const FString FieldName = (*It)->GetName();
			const FString Token = FieldName + TEXT("=");
			int32 TokenIndex = Result.Find(Token, ESearchCase::IgnoreCase);
			if (TokenIndex == INDEX_NONE)
			{
				continue;
			}
			int32 ValueStart = TokenIndex + Token.Len();
			int32 ValueEnd = ValueStart;
			while (ValueEnd < Result.Len() && Result[ValueEnd] != TEXT(',') && Result[ValueEnd] != TEXT(')'))
			{
				++ValueEnd;
			}
			const FString ValueText = Result.Mid(ValueStart, ValueEnd - ValueStart).TrimStartAndEnd();
			if (ValueText.IsEmpty())
			{
				continue;
			}

			if (Enum != nullptr)
			{
				// ImportText accepts an undeclared enum name and stores the underlying default,
				// so the struct would look imported while carrying a value the 5.0 enum has no
				// entry for. Refuse it by name, the same way the JSON enum path does.
				const bool bKnown = Enum != nullptr
					&& (Enum->GetValueByNameString(ValueText, EGetByNameFlags::CheckAuthoredName) != INDEX_NONE
						|| Enum->GetValueByNameString(FString::Printf(TEXT("%s::%s"), *Enum->GetName(), *ValueText),
							EGetByNameFlags::CheckAuthoredName) != INDEX_NONE);
				if (!bKnown)
				{
					OutReason = FString::Printf(TEXT("value '%s' is not declared by enum '%s' (property '%s')"),
						*ValueText, Enum != nullptr ? *Enum->GetName() : TEXT("?"), *FieldName);
					return false;
				}
				continue;
			}

			if (ValueText.Contains(TEXT("'")))
			{
				continue;
			}
			FString Reason;
			UObject* Loaded = ResolveObjectReference(ValueText, ObjectField, Reason);
			if (Loaded == nullptr)
			{
				// CircularThrobber.Image keeps the engine's None value for an unresolved
				// brush resource (Umg_Throb1_A/B baselines). Every other struct import -
				// notably UImage.Brush - must reject a reference that does not resolve.
				const bool bThrobberImage = PropertyName.Equals(TEXT("Image"), ESearchCase::IgnoreCase)
					&& TargetClassName.Contains(TEXT("CircularThrobber"));
				if (bThrobberImage)
				{
					Result = Result.Left(ValueStart) + TEXT("None") + Result.Mid(ValueEnd);
					continue;
				}
				OutReason = Reason;
				return false;
			}
			if (IsNonUiMaterial(Loaded, OutReason))
			{
				return false;
			}
			const FString Canonical = FString::Printf(TEXT("%s'%s'"),
				*Loaded->GetClass()->GetName(), *Loaded->GetPathName());
			Result = Result.Left(ValueStart) + Canonical + Result.Mid(ValueEnd);
		}
		OutText = Result;
		return true;
	}

	bool ApplyJsonValueToProperty(UObject* Target, const FString& PropertyName,
		const TSharedPtr<FJsonValue>& Value, FString& OutCode, FString& OutReason)
	{
		if (Target == nullptr)
		{
			OutCode = CodeWidgetNotFound;
			OutReason = TEXT("no target object to write to");
			return false;
		}
		// Case-insensitive walk over the class chain, mirroring ForgeMindIR::FindPropertyOnStruct.
		// Not a nicety: the IR and DSL vocabulary is camelCase ("visibility", "text") while the
		// engine declares PascalCase UPROPERTYs, so the exact-name FindFProperty would have
		// answered PROPERTY_NOT_FOUND for every single widget property the domain writes.
		FProperty* Property = nullptr;
		for (TFieldIterator<FProperty> It(Target->GetClass(), EFieldIteratorFlags::IncludeSuper); It; ++It)
		{
			if ((*It)->GetName().Equals(PropertyName, ESearchCase::IgnoreCase))
			{
				Property = *It;
				break;
			}
		}
		if (Property == nullptr)
		{
			OutCode = CodePropertyNotFound;
			OutReason = FString::Printf(TEXT("property '%s' not found on %s"), *PropertyName, *Target->GetClass()->GetName());
			return false;
		}
		if (!Value.IsValid())
		{
			return true;
		}

		void* ValueData = Property->ContainerPtrToValuePtr<void>(Target);

		// A text property holds an FText, and an FText is authored whole: namespace, key and source
		// string. A bare string carries neither namespace nor key, so the localization pipeline has
		// nothing to gather and no stable identity for a translation to attach to - and inventing a
		// key here (a random one, or one derived from a name that may later change) would orphan
		// translations silently. So the structured form is required and the bare form is refused by
		// name. A value that already speaks the engine's text grammar (NSLOCTEXT / LOCTEXT / INVTEXT
		// or a quoted literal) is left to ImportText, which parses exactly that.
		if (const FTextProperty* TextProperty = CastField<FTextProperty>(Property))
		{
			if (Value->Type == EJson::Object)
			{
				const TSharedPtr<FJsonObject> TextObject = Value->AsObject();
				FString TextNamespace;
				FString TextKey;
				FString TextSource;
				if (TextObject.IsValid()
					&& TextObject->TryGetStringField(TEXT("namespace"), TextNamespace)
					&& TextObject->TryGetStringField(TEXT("key"), TextKey)
					&& TextObject->TryGetStringField(TEXT("source"), TextSource))
				{
					TextProperty->SetPropertyValue(ValueData,
						FText::ChangeKey(FTextKey(TextNamespace), FTextKey(TextKey), FText::FromString(TextSource)));
					return true;
				}
				OutCode = CodeInvalidValue;
				OutReason = FString::Printf(TEXT("property '%s' is an FText: it is authored as {namespace, key, source}"), *PropertyName);
				return false;
			}
			if (Value->Type == EJson::String)
			{
				const FString Source = Value->AsString();
				const bool bTextGrammar = Source.StartsWith(TEXT("NSLOCTEXT("))
					|| Source.StartsWith(TEXT("LOCTEXT("))
					|| Source.StartsWith(TEXT("INVTEXT("))
					|| (Source.Len() >= 2 && Source.StartsWith(TEXT("\"")) && Source.EndsWith(TEXT("\"")));
				if (!bTextGrammar)
				{
					OutCode = CodeInvalidValue;
					OutReason = FString::Printf(TEXT("property '%s' is an FText: a bare string carries no namespace or key, so it cannot be gathered for translation; author it as {namespace, key, source}"), *PropertyName);
					return false;
				}
			}
		}

		// Single object / class reference authored as an asset path string. The quoted import grammar
		// (Class'...' / Object'...) keeps going through ImportText below; a bare path is resolved here.
		// A widget-tree reference is resolved first: when the write targets a widget inside a widget
		// blueprint, the string can name a sibling widget in the same tree (ToolTipWidget=TipBody),
		// which is the spelling the designer itself authors - the Details panel's widget picker lists
		// tree widgets, not asset paths. The tree match runs before the asset lookup, because both
		// would accept the same string and the in-tree reading is the one the author stated.
		if (const FObjectPropertyBase* ObjectProperty = CastField<FObjectPropertyBase>(Property))
		{
			if (Value->Type == EJson::String && !Value->AsString().Contains(TEXT("'")))
			{
				if (UWidget* TargetWidget = Cast<UWidget>(Target))
				{
					if (const UWidgetBlueprint* OwnerBlueprint = TargetWidget->GetTypedOuter<UWidgetBlueprint>())
					{
						if (OwnerBlueprint->WidgetTree != nullptr)
						{
							UWidget* TreeWidget = OwnerBlueprint->WidgetTree->FindWidget(FName(*Value->AsString()));
							if (TreeWidget != nullptr && TreeWidget != Target
								&& (ObjectProperty->PropertyClass == nullptr || TreeWidget->IsA(ObjectProperty->PropertyClass)))
							{
								ObjectProperty->SetObjectPropertyValue(ValueData, TreeWidget);
								return true;
							}
						}
					}
				}
				FString ReferenceReason;
				UObject* Referenced = ResolveObjectReference(Value->AsString(), Property, ReferenceReason);
				if (Referenced == nullptr)
				{
					OutCode = CodeInvalidValue;
					OutReason = FString::Printf(TEXT("property '%s': %s"), *PropertyName, *ReferenceReason);
					return false;
				}
				ObjectProperty->SetObjectPropertyValue(ValueData, Referenced);
				return true;
			}
		}
		
		// Array of object / class references authored as asset path strings: resolve every element
		// before touching the array, so a bad path refuses the whole write instead of leaving a
		// partially filled array behind.
		if (const FArrayProperty* ReferenceArray = CastField<FArrayProperty>(Property))
		{
			if (Value->Type == EJson::Array && CastField<FObjectPropertyBase>(ReferenceArray->Inner) != nullptr)
			{
				const TArray<TSharedPtr<FJsonValue>>& Elements = Value->AsArray();
				TArray<UObject*> Resolved;
				for (const TSharedPtr<FJsonValue>& Element : Elements)
				{
					if (Element->Type != EJson::String)
					{
						OutCode = CodeInvalidValue;
						OutReason = FString::Printf(TEXT("property '%s': object reference arrays are authored as asset path strings"), *PropertyName);
						return false;
					}
					FString ReferenceReason;
					UObject* Referenced = ResolveObjectReference(Element->AsString(), ReferenceArray->Inner, ReferenceReason);
					if (Referenced == nullptr)
					{
						OutCode = CodeInvalidValue;
						OutReason = FString::Printf(TEXT("property '%s': %s"), *PropertyName, *ReferenceReason);
						return false;
					}
					Resolved.Add(Referenced);
				}
				FScriptArrayHelper Helper(ReferenceArray, ValueData);
				Helper.EmptyAndAddUninitializedValues(Resolved.Num());
				for (int32 Index = 0; Index < Resolved.Num(); ++Index)
				{
					CastField<FObjectPropertyBase>(ReferenceArray->Inner)->SetObjectPropertyValue(Helper.GetRawPtr(Index), Resolved[Index]);
				}
				return true;
			}
		}
		
		// A vector assignment must carry exactly as many components as the target vector
		// declares: three keys for an FVector4 are refused instead of padded with the
		// default, four keys for an FVector are refused instead of trimmed. Vector
		// dimensions are never changed by an assignment, in any domain. The check also
		// rewrites the keys to the authored spelling ("X", not "x"): FJsonObjectConverter
		// matches JSON keys case-sensitively against the property names and silently skips
		// the ones it does not recognize, so the lowercase IR/DSL vocabulary would otherwise
		// store nothing at all while still reporting success.
		TSharedPtr<FJsonValue> EffectiveValue = Value;
		if (const FStructProperty* VectorStruct = CastField<FStructProperty>(Property))
		{
			TArray<FString> VectorComponents;
			if (VectorStruct->Struct != nullptr)
			{
				const FName VectorStructName = VectorStruct->Struct->GetFName();
				if (VectorStructName == TEXT("Vector2D"))
				{
					VectorComponents = { TEXT("X"), TEXT("Y") };
				}
				else if (VectorStructName == TEXT("Vector"))
				{
					VectorComponents = { TEXT("X"), TEXT("Y"), TEXT("Z") };
				}
				else if (VectorStructName == TEXT("Vector4"))
				{
					VectorComponents = { TEXT("X"), TEXT("Y"), TEXT("Z"), TEXT("W") };
				}
			}
			if (VectorComponents.Num() > 0 && Value->Type == EJson::Object)
			{
				const TSharedPtr<FJsonObject> Object = Value->AsObject();
				TMap<FString, TSharedPtr<FJsonValue>> Claimed;
				for (const auto& Pair : Object->Values)
				{
					const FString* Matched = VectorComponents.FindByPredicate([&Pair](const FString& Component)
					{
						return Component.Equals(Pair.Key, ESearchCase::IgnoreCase);
					});
					if (Matched == nullptr)
					{
						OutCode = CodeInvalidValue;
						OutReason = FString::Printf(TEXT("property '%s' is an %s: '%s' is not one of its %d components (%s)"),
							*PropertyName, *VectorStruct->Struct->GetName(), *Pair.Key,
							VectorComponents.Num(), *FString::Join(VectorComponents, TEXT(", ")));
						return false;
					}
					Claimed.Add(*Matched, Pair.Value);
				}
				if (Claimed.Num() != VectorComponents.Num())
				{
					OutCode = CodeInvalidValue;
					OutReason = FString::Printf(TEXT("property '%s' is an %s: the assignment carries %d component(s) but the target has %d - vector dimensions are never padded or trimmed"),
						*PropertyName, *VectorStruct->Struct->GetName(), Claimed.Num(), VectorComponents.Num());
					return false;
				}
				TSharedPtr<FJsonObject> Normalized = MakeShared<FJsonObject>();
				for (const FString& Component : VectorComponents)
				{
					Normalized->SetField(Component, Claimed[Component]);
				}
				EffectiveValue = MakeShared<FJsonValueObject>(Normalized);
			}
		}

		bool bImported = false;
		if (EffectiveValue->Type == EJson::Object || EffectiveValue->Type == EJson::Array)
		{
			// Struct and container properties do not take JSON through ImportText, so the
			// JsonUtilities converter is used - the same conversion the Details panel drives.
			if (EffectiveValue->Type == EJson::Object)
			{
				if (const FStructProperty* TargetStruct = CastField<FStructProperty>(Property))
				{
					FString ResolveReason;
					if (!ResolveNestedObjectReferences(EffectiveValue, TargetStruct->Struct, ResolveReason))
					{
						OutCode = CodeInvalidValue;
						OutReason = ResolveReason;
						return false;
					}
				}
			}
			bImported = FJsonObjectConverter::JsonValueToUProperty(EffectiveValue, Property, ValueData);
		}
		else
		{
			FString ImportText;
			if (Value->Type == EJson::String)
			{
				ImportText = Value->AsString();
				if (const FStructProperty* StructForImport = CastField<FStructProperty>(Property))
				{
					FString Normalized;
					FString NormalizeReason;
					if (!CanonicalizeStructImportText(ImportText, StructForImport->Struct,
						Property->GetName(), Target != nullptr ? Target->GetClass()->GetName() : FString(),
						Normalized, NormalizeReason))
					{
						OutCode = CodeInvalidValue;
						OutReason = NormalizeReason;
						return false;
					}
					ImportText = Normalized;
				}
			}
			else if (Value->Type == EJson::Number)
			{
				ImportText = FString::SanitizeFloat(Value->AsNumber());
			}
			else if (Value->Type == EJson::Boolean)
			{
				ImportText = Value->AsBool() ? TEXT("true") : TEXT("false");
			}
			else
			{
				OutCode = CodeInvalidValue;
				OutReason = TEXT("unsupported JSON value type for property import");
				return false;
			}
			const TCHAR* TextPtr = *ImportText;
			bImported = Property->ImportText(TextPtr, ValueData, PPF_None, Target) != nullptr;
		}

		if (!bImported)
		{
			OutCode = CodeInvalidValue;
			OutReason = FString::Printf(TEXT("value cannot be assigned to property '%s'"), *PropertyName);
			return false;
		}
		return true;
	}

	void ApplySlotProperties(UPanelSlot* Slot, const TSharedPtr<FJsonObject>& SlotProps, TArray<FString>& OutFailures)
	{
		if (Slot == nullptr || !SlotProps.IsValid())
		{
			return;
		}

		// One branch per concrete slot class: the setters these vocabulary keys map to are
		// declared on the classes themselves (UPanelSlot has no SetPadding), so the dispatch
		// cannot be avoided - but every branch ends in ReportLeftovers, so no key can be
		// dropped without a code being named for it.
		if (UCanvasPanelSlot* Canvas = Cast<UCanvasPanelSlot>(Slot))
		{
			// No ApplyPaddingKey / ApplyAlignmentKeys here: UCanvasPanelSlot carries neither setter.
			ApplyCanvasAlignKeys(Canvas, SlotProps, OutFailures);
			ApplyCanvasKeys(Canvas, SlotProps, OutFailures);
			ReportLeftovers(Slot, SlotProps, CanvasSlotKeys(), OutFailures);
			return;
		}
		if (UHorizontalBoxSlot* Box = Cast<UHorizontalBoxSlot>(Slot))
		{
			ApplyPaddingKey(Box, SlotProps, OutFailures);
			ApplyAlignmentKeys(Box, SlotProps, OutFailures);
			ApplyBoxSizeKeys(Box, SlotProps, OutFailures);
			ReportLeftovers(Slot, SlotProps, BoxSlotKeys(), OutFailures);
			return;
		}
		if (UVerticalBoxSlot* Box = Cast<UVerticalBoxSlot>(Slot))
		{
			ApplyPaddingKey(Box, SlotProps, OutFailures);
			ApplyAlignmentKeys(Box, SlotProps, OutFailures);
			ApplyBoxSizeKeys(Box, SlotProps, OutFailures);
			ReportLeftovers(Slot, SlotProps, BoxSlotKeys(), OutFailures);
			return;
		}
		if (UGridSlot* Grid = Cast<UGridSlot>(Slot))
		{
			ApplyPaddingKey(Grid, SlotProps, OutFailures);
			ApplyAlignmentKeys(Grid, SlotProps, OutFailures);
			ApplyGridKeys(Grid, SlotProps, OutFailures);
			ReportLeftovers(Slot, SlotProps, GridSlotKeys(), OutFailures);
			return;
		}
		if (UWrapBoxSlot* Wrap = Cast<UWrapBoxSlot>(Slot))
		{
			ApplyPaddingKey(Wrap, SlotProps, OutFailures);
			ApplyAlignmentKeys(Wrap, SlotProps, OutFailures);
			ApplyWrapKeys(Wrap, SlotProps, OutFailures);
			ReportLeftovers(Slot, SlotProps, WrapSlotKeys(), OutFailures);
			return;
		}
		if (UUniformGridSlot* Uniform = Cast<UUniformGridSlot>(Slot))
		{
			ApplyAlignmentKeys(Uniform, SlotProps, OutFailures);
			if (const TSharedPtr<FJsonValue> Row = SlotProps->TryGetField(TEXT("row")))
			{
				double Value = 0.0;
				if (ReadNumber(Row, Value)) { Uniform->SetRow(static_cast<int32>(Value)); }
			}
			if (const TSharedPtr<FJsonValue> Column = SlotProps->TryGetField(TEXT("column")))
			{
				double Value = 0.0;
				if (ReadNumber(Column, Value)) { Uniform->SetColumn(static_cast<int32>(Value)); }
			}
			// padding / rowSpan / columnSpan / layer / nudge reach ReportLeftovers through
			// the narrower key set, which is the point: the IR table promises them here and
			// 5.0 does not carry them.
			ReportLeftovers(Slot, SlotProps, UniformGridSlotKeys(), OutFailures);
			return;
		}

		if (auto* Plain = Cast<UOverlaySlot>(Slot))
		{
			ApplyPaddingKey(Plain, SlotProps, OutFailures);
			ApplyAlignmentKeys(Plain, SlotProps, OutFailures);
			ReportLeftovers(Slot, SlotProps, PlainSlotKeys(), OutFailures);
			return;
		}
		// The remaining single-purpose slots all expose the same three setters, so one
		// generic lambda covers them without repeating the body eight times.
		auto ApplyPlainSlot = [&](auto* Typed) -> bool
		{
			if (Typed == nullptr)
			{
				return false;
			}
			ApplyPaddingKey(Typed, SlotProps, OutFailures);
			ApplyAlignmentKeys(Typed, SlotProps, OutFailures);
			ReportLeftovers(Slot, SlotProps, PlainSlotKeys(), OutFailures);
			return true;
		};
		if (ApplyPlainSlot(Cast<UScrollBoxSlot>(Slot))) { return; }
		if (ApplyPlainSlot(Cast<UButtonSlot>(Slot))) { return; }
		if (ApplyPlainSlot(Cast<USizeBoxSlot>(Slot))) { return; }
		if (ApplyPlainSlot(Cast<UScaleBoxSlot>(Slot))) { return; }
		if (ApplyPlainSlot(Cast<UWidgetSwitcherSlot>(Slot))) { return; }
		if (ApplyPlainSlot(Cast<UBackgroundBlurSlot>(Slot))) { return; }
		if (ApplyPlainSlot(Cast<UBorderSlot>(Slot))) { return; }

		// Unknown slot class (a panel added by a plugin, or UPanelSlot itself): report
		// every key rather than pretending the write landed.
		for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : SlotProps->Values)
		{
			ReportUnsupported(OutFailures, Pair.Key, Slot->GetClass());
		}
	}

	TSharedPtr<FJsonObject> SlotPropertiesToJson(const UPanelSlot* Slot)
	{
		if (Slot == nullptr)
		{
			return nullptr;
		}

		TSharedRef<FJsonObject> Out = MakeShared<FJsonObject>();
		ReadLayoutKeys(Slot, Out);

		if (const UCanvasPanelSlot* Canvas = Cast<UCanvasPanelSlot>(Slot))
		{
			const FAnchors Anchors = Canvas->GetAnchors();
			TSharedRef<FJsonObject> Min = MakeShared<FJsonObject>();
			Min->SetNumberField(TEXT("x"), Anchors.Minimum.X);
			Min->SetNumberField(TEXT("y"), Anchors.Minimum.Y);
			TSharedRef<FJsonObject> Max = MakeShared<FJsonObject>();
			Max->SetNumberField(TEXT("x"), Anchors.Maximum.X);
			Max->SetNumberField(TEXT("y"), Anchors.Maximum.Y);
			TSharedRef<FJsonObject> Anchor = MakeShared<FJsonObject>();
			Anchor->SetObjectField(TEXT("min"), Min);
			Anchor->SetObjectField(TEXT("max"), Max);
			Out->SetObjectField(TEXT("anchor"), Anchor);

			const FMargin Offsets = Canvas->GetOffsets();
			TSharedRef<FJsonObject> OffsetJson = MakeShared<FJsonObject>();
			OffsetJson->SetNumberField(TEXT("left"), Offsets.Left);
			OffsetJson->SetNumberField(TEXT("top"), Offsets.Top);
			OffsetJson->SetNumberField(TEXT("right"), Offsets.Right);
			OffsetJson->SetNumberField(TEXT("bottom"), Offsets.Bottom);
			Out->SetObjectField(TEXT("offsets"), OffsetJson);

			const FVector2D Alignment = Canvas->GetAlignment();
			TSharedRef<FJsonObject> AlignmentJson = MakeShared<FJsonObject>();
			AlignmentJson->SetNumberField(TEXT("x"), Alignment.X);
			AlignmentJson->SetNumberField(TEXT("y"), Alignment.Y);
			Out->SetObjectField(TEXT("alignment"), AlignmentJson);

			Out->SetNumberField(TEXT("zOrder"), Canvas->GetZOrder());
			Out->SetBoolField(TEXT("autoSize"), Canvas->GetAutoSize());
			return Out;
		}

		if (Cast<UHorizontalBoxSlot>(Slot) != nullptr || Cast<UVerticalBoxSlot>(Slot) != nullptr)
		{
			// FSlateChildSize reads back as the pair the writer consumes, so a round trip
			// produces the same two keys instead of a nested struct shape.
			const TSharedPtr<FJsonValue> Size = ReadSlotKey(Slot, TEXT("Size"));
			if (Size.IsValid() && Size->Type == EJson::Object)
			{
				const TSharedPtr<FJsonObject>* Obj = AsObject(Size);
				if (Obj != nullptr)
				{
					Out->SetField(TEXT("sizeRule"), (*Obj)->TryGetField(TEXT("rule")));
					Out->SetField(TEXT("sizeValue"), (*Obj)->TryGetField(TEXT("value")));
				}
			}
			return Out;
		}

		if (Cast<UGridSlot>(Slot) != nullptr)
		{
			for (const TPair<FString, FString>& Entry : TArray<TPair<FString, FString>>{
				{ TEXT("row"), TEXT("Row") }, { TEXT("column"), TEXT("Column") },
				{ TEXT("rowSpan"), TEXT("RowSpan") }, { TEXT("columnSpan"), TEXT("ColumnSpan") },
				{ TEXT("layer"), TEXT("Layer") }, { TEXT("nudge"), TEXT("Nudge") }})
			{
				if (const TSharedPtr<FJsonValue> Value = ReadSlotKey(Slot, *Entry.Value))
				{
					Out->SetField(Entry.Key, Value);
				}
			}
			return Out;
		}

		if (Cast<UUniformGridSlot>(Slot) != nullptr)
		{
			for (const TPair<FString, FString>& Entry : TArray<TPair<FString, FString>>{
				{ TEXT("row"), TEXT("Row") }, { TEXT("column"), TEXT("Column") }})
			{
				if (const TSharedPtr<FJsonValue> Value = ReadSlotKey(Slot, *Entry.Value))
				{
					Out->SetField(Entry.Key, Value);
				}
			}
			return Out;
		}

		if (Cast<UWrapBoxSlot>(Slot) != nullptr)
		{
			for (const TPair<FString, FString>& Entry : TArray<TPair<FString, FString>>{
				{ TEXT("bFillEmptySpace"), TEXT("bFillEmptySpace") },
				{ TEXT("fillSpanWhenLessThan"), TEXT("FillSpanWhenLessThan") },
				{ TEXT("bForceNewLine"), TEXT("bForceNewLine") }})
			{
				if (const TSharedPtr<FJsonValue> Value = ReadSlotKey(Slot, *Entry.Value))
				{
					Out->SetField(Entry.Key, Value);
				}
			}
			return Out;
		}

		return Out;
	}
}

// ---- add_widget_binding ----

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleAddWidgetBinding(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	Result->SetBoolField(TEXT("bound"), false);

	FString AssetPath;
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("path"), AssetPath)
			&& !Payload->TryGetStringField(TEXT("assetPath"), AssetPath)) || AssetPath.IsEmpty())
	{
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: path, propertyName (Widget.Property), sourcePath (function name)"));
		return Result;
	}
	UWidgetBlueprint* WidgetBP = Cast<UWidgetBlueprint>(ResolveBlueprint(AssetPath));
	FString Reason;
	if (!ForgeMindBlueprintUtils::ApplyWidgetFunctionBinding(WidgetBP, Payload, Reason))
	{
		Result->SetBoolField(TEXT("bound"), false);
		Result->SetStringField(TEXT("reason"), Reason);
		return Result;
	}

	TSharedPtr<FJsonObject> Compile = MakeShared<FJsonObject>();
	Compile->SetStringField(TEXT("path"), AssetPath);
	ForgeMindBlueprintUtils::CompileAndCollectDiagnostics(WidgetBP, Compile);
	Result->SetBoolField(TEXT("bound"), true);
	FString PropertyPath;
	Payload->TryGetStringField(TEXT("propertyName"), PropertyPath);
	Result->SetStringField(TEXT("propertyName"), PropertyPath);
	return Result;
}

// ---- add_widget_child ----

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleAddWidgetChild(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString AssetPath;
	FString ClassName;
	FString WidgetName;
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("path"), AssetPath)
			&& !Payload->TryGetStringField(TEXT("assetPath"), AssetPath)) || AssetPath.IsEmpty()
		|| !Payload->TryGetStringField(TEXT("class"), ClassName) || ClassName.IsEmpty()
		|| !Payload->TryGetStringField(TEXT("name"), WidgetName) || WidgetName.IsEmpty())
	{
		Result->SetBoolField(TEXT("added"), false);
		Result->SetStringField(TEXT("code"), CodeInvalidValue);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: path (widget blueprint asset path), class (widget class name, e.g. TextBlock, ScrollBox, VerticalBox), name (widget name); optional: parent (parent widget name, defaults to root), slot (panel slot attributes), promote, force"));
		return Result;
	}

	UBlueprint* Blueprint = ResolveBlueprint(AssetPath);
	if (Blueprint == nullptr)
	{
		Fail(Result, TEXT("added"), CodeWidgetNotFound, FString::Printf(TEXT("Blueprint '%s' not found"), *AssetPath));
		return Result;
	}

	UWidgetBlueprint* WidgetBP = Cast<UWidgetBlueprint>(Blueprint);
	if (WidgetBP == nullptr || WidgetBP->WidgetTree == nullptr)
	{
		Fail(Result, TEXT("added"), CodeWidgetTypeMismatch, TEXT("This blueprint is not a Widget Blueprint (must have a Widget Tree)"));
		return Result;
	}

	UClass* WidgetClass = ResolveWidgetClass(ClassName);
	if (WidgetClass == nullptr)
	{
		Fail(Result, TEXT("added"), CodeWidgetTypeMismatch, FString::Printf(TEXT("'%s' is not a valid widget class (must derive from UWidget, e.g. TextBlock, ScrollBox, VerticalBox)"), *ClassName));
		return Result;
	}

	// Widget names are unique across the whole tree (UMG IR rules section 8.1). With
	// force the call degrades to "promote the existing widget", which is what the
	// designer does when an already-promoted widget is dropped again; without it the
	// refusal has to carry its own code, because collapsing it into a slot problem is
	// what made a duplicate name look like a layout error.
	UWidget* Existing = WidgetBP->WidgetTree->FindWidget(FName(*WidgetName));
	if (Existing != nullptr)
	{
		bool bForce = false;
		Payload->TryGetBoolField(TEXT("force"), bForce);
		if (bForce)
		{
			bool bPromoteExisting = true;
			Payload->TryGetBoolField(TEXT("promote"), bPromoteExisting);
			if (bPromoteExisting)
			{
				Existing->bIsVariable = true;
			}
			Blueprint->MarkPackageDirty();
			FBlueprintEditorUtils::MarkBlueprintAsStructurallyModified(Blueprint);
			FKismetEditorUtilities::CompileBlueprint(Blueprint);
			Result->SetBoolField(TEXT("added"), true);
			Result->SetBoolField(TEXT("dirty"), Blueprint->GetPackage()->IsDirty());
			Result->SetStringField(TEXT("name"), WidgetName);
			Result->SetStringField(TEXT("class"), Existing->GetClass()->GetName());
			Result->SetStringField(TEXT("note"), TEXT("Widget already existed; bIsVariable was set to true (force mode)"));
			return Result;
		}
		Fail(Result, TEXT("added"), CodeWidgetAlreadyExists, FString::Printf(TEXT("A widget named '%s' already exists in this Widget Blueprint"), *WidgetName));
		return Result;
	}

	// Resolve the parent before creating anything, so a refusal cannot leave an orphan
	// widget registered in the tree.
	FString ParentName;
	FString ContentSlot;
	UWidget* ParentWidget = nullptr;
	UWidget* RootWidget = WidgetBP->WidgetTree->RootWidget.Get();
	const bool bExplicitParent = Payload->TryGetStringField(TEXT("parent"), ParentName) && !ParentName.IsEmpty();
	INamedSlotInterface* NamedHost = nullptr;
	if (bExplicitParent)
	{
		ParentWidget = WidgetBP->WidgetTree->FindWidget(FName(*ParentName));
		if (ParentWidget == nullptr)
		{
			Fail(Result, TEXT("added"), CodeWidgetNotFound, FString::Printf(TEXT("Parent widget '%s' not found in the widget tree"), *ParentName));
			return Result;
		}
		if (!ParentWidget->IsA<UPanelWidget>())
		{
			// Not a panel: the one legal alternative is a named-content host (ExpandableArea
			// and friends, INamedSlotInterface) addressed with a contentSlot naming which of
			// its named slots receives the widget. Without that name the call is refused -
			// silently picking a slot for the caller is how an IR ends up attached somewhere
			// it never asked for.
			NamedHost = Cast<INamedSlotInterface>(ParentWidget);
			const bool bHasContentSlot = Payload->TryGetStringField(TEXT("contentSlot"), ContentSlot) && !ContentSlot.IsEmpty();
			if (NamedHost == nullptr || !bHasContentSlot)
			{
				Fail(Result, TEXT("added"), CodeSlotMismatch, FString::Printf(TEXT("Parent widget '%s' is not a panel widget and cannot hold children%s"),
					*ParentName,
					NamedHost != nullptr ? TEXT("; it is a named-content host, so name one of its content slots via contentSlot") : TEXT("")));
				return Result;
			}
			bool bKnownSlot = false;
			TArray<FName> SlotNames;
			NamedHost->GetSlotNames(SlotNames);
			TArray<FString> KnownNames;
			for (const FName& SlotName : SlotNames)
			{
				KnownNames.Add(SlotName.ToString());
				if (SlotName == FName(*ContentSlot))
				{
					bKnownSlot = true;
				}
			}
			if (!bKnownSlot)
			{
				Fail(Result, TEXT("added"), CodeInvalidValue, FString::Printf(TEXT("'%s' carries no content slot '%s' (its content slots: %s)"),
					*ParentName, *ContentSlot, *FString::Join(KnownNames, TEXT(", "))));
				return Result;
			}
		}
	}
	else
	{
		ParentWidget = RootWidget;
	}

	UWidget* NewWidget = WidgetBP->WidgetTree->ConstructWidget<UWidget>(WidgetClass, FName(*WidgetName));
	if (NewWidget == nullptr)
	{
		Fail(Result, TEXT("added"), TEXT("CREATE_FAILED"), FString::Printf(TEXT("Failed to create widget of class '%s'"), *ClassName));
		return Result;
	}

	// Promote to variable so the graph can reach the widget through a Get node, like the
	// designer's "Promote to Variable" checkbox: the compiler then creates an
	// FObjectProperty named after the widget on the generated class.
	bool bPromote = true;
	Payload->TryGetBoolField(TEXT("promote"), bPromote);
	NewWidget->bIsVariable = bPromote;

	UPanelSlot* CreatedSlot = nullptr;
	if (NamedHost != nullptr)
	{
		// Named content: the widget stays owned by the tree and is referenced by the named
		// slot (SetContentForSlot) - the same shape the UMG designer authors when a widget
		// is dropped into the header / body area of an ExpandableArea. Named slots carry no
		// panel slot object, so there is no slot-attribute half for this attach.
		NamedHost->SetContentForSlot(FName(*ContentSlot), NewWidget);
	}
	else if (RootWidget == nullptr && !bExplicitParent)
	{
		// Nothing to attach to yet: this widget becomes the tree root.
		WidgetBP->WidgetTree->RootWidget = NewWidget;
	}
	else
	{
		UPanelWidget* ParentPanel = Cast<UPanelWidget>(ParentWidget);
		if (ParentPanel == nullptr)
		{
			// A named parent is already checked above, so this is the "no parent given and
			// the root is not a panel" case. It used to build a CanvasPanel, rename it and
			// hang both widgets underneath - a tree rewrite nobody asked for, which is how
			// a single-child container ended up reporting success with a different graph
			// than the IR described. Refuse instead.
			WidgetBP->WidgetTree->RemoveWidget(NewWidget);
			Fail(Result, TEXT("added"), CodeSlotMismatch, FString::Printf(TEXT("The root widget '%s' is not a panel widget and cannot hold children; name a panel parent"),
				RootWidget != nullptr ? *RootWidget->GetFName().ToString() : TEXT("(none)")));
			return Result;
		}

		// UPanelWidget::CanHaveMultipleChildren (PanelWidget.h L114) is the engine's own
		// capacity rule. AddChild is not inspected, so the guard has to run first.
		if (!ParentPanel->CanHaveMultipleChildren() && ParentPanel->GetChildrenCount() > 0)
		{
			WidgetBP->WidgetTree->RemoveWidget(NewWidget);
			Fail(Result, TEXT("added"), CodeSlotCapacity, FString::Printf(TEXT("Panel widget '%s' holds a single child and already has one"), *ParentPanel->GetFName().ToString()));
			return Result;
		}

		CreatedSlot = ParentPanel->AddChild(NewWidget);
		if (CreatedSlot == nullptr)
		{
			WidgetBP->WidgetTree->RemoveWidget(NewWidget);
			Fail(Result, TEXT("added"), CodeSlotMismatch, FString::Printf(TEXT("AddChild produced no slot on '%s' (the widget class is not accepted by this panel)"),
				*ParentPanel->GetFName().ToString()));
			return Result;
		}
	}

	// Slot attributes: the layout half of the tree. A failure here is reported but does
	// not undo the attach, matching the domain's "partial success is not rolled back"
	// rule (UMG IR rules section 4; Tasks UMG-Patch type and error semantics, question 3).
	const TSharedPtr<FJsonObject>* SlotProps = nullptr;
	if (Payload->TryGetObjectField(TEXT("slot"), SlotProps) && SlotProps != nullptr)
	{
		if (CreatedSlot != nullptr)
		{
			TArray<FString> SlotFailures;
			ApplySlotProperties(CreatedSlot, *SlotProps, SlotFailures);
			if (SlotFailures.Num() > 0)
			{
				TArray<TSharedPtr<FJsonValue>> Entries;
				for (const FString& Failure : SlotFailures)
				{
					Entries.Add(MakeShared<FJsonValueString>(Failure));
				}
				Result->SetArrayField(TEXT("slotFailures"), Entries);
			}
		}
		else
		{
			TArray<TSharedPtr<FJsonValue>> Entries;
			Entries.Add(MakeShared<FJsonValueString>(FString::Printf(TEXT("%s: slot attributes were requested but the widget is the tree root and has no panel slot"), CodeSlotMismatch)));
			Result->SetArrayField(TEXT("slotFailures"), Entries);
		}
	}

	Blueprint->MarkPackageDirty();
	FBlueprintEditorUtils::MarkBlueprintAsStructurallyModified(Blueprint);
	FKismetEditorUtilities::CompileBlueprint(Blueprint);

	Result->SetBoolField(TEXT("added"), true);
	Result->SetBoolField(TEXT("dirty"), Blueprint->GetPackage()->IsDirty());
	Result->SetStringField(TEXT("name"), WidgetName);
	Result->SetStringField(TEXT("class"), WidgetClass->GetName());
	Result->SetStringField(TEXT("parent"), ParentWidget != nullptr ? ParentWidget->GetFName().ToString() : TEXT(""));
	if (CreatedSlot != nullptr)
	{
		Result->SetStringField(TEXT("slotClass"), CreatedSlot->GetClass()->GetName());
	}
	return Result;
}

// ---- remove_widget_child ----

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleRemoveWidgetChild(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString AssetPath;
	FString WidgetName;
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("path"), AssetPath)
			&& !Payload->TryGetStringField(TEXT("assetPath"), AssetPath)) || AssetPath.IsEmpty()
		|| !Payload->TryGetStringField(TEXT("name"), WidgetName) || WidgetName.IsEmpty())
	{
		Result->SetBoolField(TEXT("removed"), false);
		Result->SetStringField(TEXT("code"), CodeInvalidValue);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: path (widget blueprint asset path), name (widget name)"));
		return Result;
	}

	UBlueprint* Blueprint = ResolveBlueprint(AssetPath);
	UWidgetBlueprint* WidgetBP = Blueprint != nullptr ? Cast<UWidgetBlueprint>(Blueprint) : nullptr;
	if (WidgetBP == nullptr || WidgetBP->WidgetTree == nullptr)
	{
		Fail(Result, TEXT("removed"), CodeWidgetTypeMismatch, FString::Printf(TEXT("No widget tree at '%s'"), *AssetPath));
		return Result;
	}

	UWidget* Widget = WidgetBP->WidgetTree->FindWidget(FName(*WidgetName));
	if (Widget == nullptr)
	{
		Fail(Result, TEXT("removed"), CodeWidgetNotFound, FString::Printf(TEXT("Widget '%s' not found in the widget tree"), *WidgetName));
		return Result;
	}

	if (WidgetBP->WidgetTree->RootWidget.Get() == Widget)
	{
		// Detaching the root would leave a widget blueprint with no content, which the
		// designer refuses too; the caller has to replace it instead.
		Fail(Result, TEXT("removed"), CodeWidgetTypeMismatch, TEXT("The root widget cannot be removed; attach a new root first, then remove this one"));
		return Result;
	}

	int32 ChildIndex = INDEX_NONE;
	UPanelWidget* Parent = UWidgetTree::FindWidgetParent(Widget, ChildIndex);
	if (Parent != nullptr && ChildIndex != INDEX_NONE)
	{
		Parent->RemoveChildAt(ChildIndex);
	}
	const bool bRemoved = WidgetBP->WidgetTree->RemoveWidget(Widget);

	if (!bRemoved)
	{
		Fail(Result, TEXT("removed"), CodeWidgetNotFound, FString::Printf(TEXT("Widget '%s' could not be detached"), *WidgetName));
		return Result;
	}

	Blueprint->MarkPackageDirty();
	FBlueprintEditorUtils::MarkBlueprintAsStructurallyModified(Blueprint);
	FKismetEditorUtilities::CompileBlueprint(Blueprint);

	Result->SetBoolField(TEXT("removed"), true);
	Result->SetStringField(TEXT("name"), WidgetName);
	Result->SetBoolField(TEXT("dirty"), Blueprint->GetPackage()->IsDirty());
	if (Parent != nullptr)
	{
		Result->SetStringField(TEXT("parent"), Parent->GetFName().ToString());
	}
	return Result;
}

// ---- set_widget_slot_property ----

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSetWidgetSlotProperty(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString AssetPath;
	FString WidgetName;
	FString PropertyName;
	// A request may state the whole slot instead of one attribute. A box size is the pair
	// sizeRule + sizeValue and FSlateChildSize is written whole, so a caller that only has the
	// single-key form cannot express it at all - the IR channel sends the object it was given.
	const TSharedPtr<FJsonObject>* WholeSlot = nullptr;
	const bool bWholeSlot = Payload.IsValid()
		&& Payload->TryGetObjectField(TEXT("properties"), WholeSlot) && WholeSlot != nullptr;
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("path"), AssetPath)
			&& !Payload->TryGetStringField(TEXT("assetPath"), AssetPath)) || AssetPath.IsEmpty()
		|| !Payload->TryGetStringField(TEXT("widget"), WidgetName) || WidgetName.IsEmpty()
		|| (!bWholeSlot && (!Payload->TryGetStringField(TEXT("property"), PropertyName) || PropertyName.IsEmpty())))
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("code"), CodeInvalidValue);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: path, widget (widget whose panel slot is edited), then either properties (the whole slot object in the IR vocabulary) or property (one slot attribute) plus value"));
		return Result;
	}

	UBlueprint* Blueprint = ResolveBlueprint(AssetPath);
	UWidgetBlueprint* WidgetBP = Blueprint != nullptr ? Cast<UWidgetBlueprint>(Blueprint) : nullptr;
	if (WidgetBP == nullptr || WidgetBP->WidgetTree == nullptr)
	{
		Fail(Result, TEXT("set"), CodeWidgetTypeMismatch, FString::Printf(TEXT("No widget tree at '%s'"), *AssetPath));
		return Result;
	}

	UWidget* Widget = WidgetBP->WidgetTree->FindWidget(FName(*WidgetName));
	if (Widget == nullptr)
	{
		Fail(Result, TEXT("set"), CodeWidgetNotFound, FString::Printf(TEXT("Widget '%s' not found in the widget tree"), *WidgetName));
		return Result;
	}

	UPanelSlot* Slot = Widget->Slot;
	if (Slot == nullptr)
	{
		// The root widget has no slot: slot attributes exist only for attached children.
		Fail(Result, TEXT("set"), CodeSlotMismatch, FString::Printf(TEXT("Widget '%s' has no panel slot (it is not attached to a parent)"), *WidgetName));
		return Result;
	}

	// One table for both forms, the same one the create path uses, so a slot attribute cannot be
	// accepted at creation and refused as a patch, or the other way round. The whole-slot form is
	// applied in a single pass: splitting it into per-key calls would break the sizeRule + sizeValue
	// pair, which the slot refuses to take half of.
	TArray<FString> Failures;
	if (bWholeSlot)
	{
		ApplySlotProperties(Slot, *WholeSlot, Failures);
	}
	else
	{
		TSharedRef<FJsonObject> Single = MakeShared<FJsonObject>();
		Single->SetField(PropertyName, Payload->TryGetField(TEXT("value")));
		ApplySlotProperties(Slot, Single, Failures);
	}

	if (Failures.Num() > 0)
	{
		Result->SetBoolField(TEXT("set"), false);
		const FString& First = Failures[0];
		// 5.0's FString::FindChar is the out-parameter form (bool FindChar(TCHAR, int32&)), it has no
		// single-argument overload returning the index.
		int32 Split = INDEX_NONE;
		const bool bHasCode = First.FindChar(TEXT(':'), Split) && Split > 0;
		Result->SetStringField(TEXT("code"), bHasCode ? First.Left(Split) : FString(CodeSlotMismatch));
		Result->SetStringField(TEXT("reason"), First);
		if (Failures.Num() > 1)
		{
			TArray<TSharedPtr<FJsonValue>> Entries;
			for (const FString& Failure : Failures)
			{
				Entries.Add(MakeShared<FJsonValueString>(Failure));
			}
			Result->SetArrayField(TEXT("slotFailures"), Entries);
		}
		return Result;
	}

	Blueprint->MarkPackageDirty();
	FBlueprintEditorUtils::MarkBlueprintAsStructurallyModified(Blueprint);
	FKismetEditorUtilities::CompileBlueprint(Blueprint);

	Result->SetBoolField(TEXT("set"), true);
	Result->SetStringField(TEXT("widget"), WidgetName);
	Result->SetStringField(TEXT("property"), PropertyName);
	Result->SetStringField(TEXT("slotClass"), Slot->GetClass()->GetName());
	Result->SetBoolField(TEXT("dirty"), Blueprint->GetPackage()->IsDirty());
	return Result;
}

// ---- list_widget_children ----

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleListWidgetChildren(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString AssetPath;
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("path"), AssetPath)
			&& !Payload->TryGetStringField(TEXT("assetPath"), AssetPath)) || AssetPath.IsEmpty())
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("code"), CodeInvalidValue);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: path (widget blueprint asset path)"));
		return Result;
	}

	UBlueprint* Blueprint = ResolveBlueprint(AssetPath);
	if (Blueprint == nullptr)
	{
		Fail(Result, TEXT("found"), CodeWidgetNotFound, FString::Printf(TEXT("Blueprint '%s' not found"), *AssetPath));
		return Result;
	}

	UWidgetBlueprint* WidgetBP = Cast<UWidgetBlueprint>(Blueprint);
	if (WidgetBP == nullptr || WidgetBP->WidgetTree == nullptr)
	{
		Fail(Result, TEXT("found"), CodeWidgetTypeMismatch, TEXT("This blueprint is not a Widget Blueprint"));
		return Result;
	}

	TArray<UWidget*> AllWidgets;
	WidgetBP->WidgetTree->GetAllWidgets(AllWidgets);
	UWidget* RootWidget = WidgetBP->WidgetTree->RootWidget.Get();

	Result->SetBoolField(TEXT("found"), true);
	Result->SetStringField(TEXT("path"), AssetPath);
	Result->SetStringField(TEXT("rootWidget"), RootWidget != nullptr ? RootWidget->GetFName().ToString() : TEXT(""));
	Result->SetNumberField(TEXT("count"), AllWidgets.Num());

	TArray<TSharedPtr<FJsonValue>> WidgetsArray;
	for (UWidget* Widget : AllWidgets)
	{
		if (Widget == nullptr)
		{
			continue;
		}
		TSharedRef<FJsonObject> Entry = WidgetToJson(Widget);
		int32 ChildIndex = INDEX_NONE;
		UPanelWidget* Parent = UWidgetTree::FindWidgetParent(Widget, ChildIndex);
		Entry->SetStringField(TEXT("parent"), Parent != nullptr ? Parent->GetFName().ToString() : TEXT(""));
		Entry->SetBoolField(TEXT("isRoot"), Widget == RootWidget);
		if (Widget->Slot != nullptr)
		{
			Entry->SetStringField(TEXT("slotClass"), Widget->Slot->GetClass()->GetName());
			if (const TSharedPtr<FJsonObject> SlotJson = SlotPropertiesToJson(Widget->Slot))
			{
				Entry->SetObjectField(TEXT("slot"), SlotJson);
			}
		}
		WidgetsArray.Add(MakeShared<FJsonValueObject>(Entry));
	}
	Result->SetArrayField(TEXT("widgets"), WidgetsArray);

	return Result;
}
		