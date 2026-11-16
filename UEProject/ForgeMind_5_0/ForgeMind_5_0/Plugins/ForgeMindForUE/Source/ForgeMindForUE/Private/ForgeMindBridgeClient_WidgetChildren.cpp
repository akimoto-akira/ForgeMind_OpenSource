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
#include "Misc/DefaultValueHelper.h"
#include "UObject/UnrealType.h"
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
			return FDefaultValueHelper::ParseBool(Value->AsString(), Out);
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
	 * Written as a template because every slot class declares these three setters on
	 * itself - UPanelSlot has no SetPadding - so the calls have to be made on the
	 * concrete type. The align decomposition lives here once: 5.0 has no EUMGLayoutType,
	 * so a horizontal word drives HorizontalAlignment, a vertical word drives
	 * VerticalAlignment, and Center / Fill address both.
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
		return Out->Values.Num() > 0 ? MakeShared<FJsonValueObject>(Out) : nullptr;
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
			if (Byte->Enum != nullptr)
			{
				// HAlign_Left -> Left, ESlateSizeRule::Fill -> Fill: the IR vocabulary carries
				// the short token, the engine stores the prefixed entry name.
				const FString Name = Byte->Enum->GetNameStringByValue(Byte->GetIntValue(Data));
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
			return MakeShared<FJsonValueNumber>(Byte->GetUnsignedIntValue(Data));
		}
		if (const FEnumProperty* Enum = CastField<FEnumProperty>(Property))
		{
			if (Enum->GetEnum() != nullptr && Enum->GetUnderlyingProperty() != nullptr)
			{
				const int64 Raw = Enum->GetUnderlyingProperty()->GetSignedIntValue(Data);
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
	 * and the designer use: "TextBlock", "UTextBlock", "/Script/UMG.TextBlock".
	 */
	UClass* ResolveWidgetClass(const FString& ClassName)
	{
		if (ClassName.StartsWith(TEXT("/")))
		{
			UClass* Found = LoadObject<UClass>(nullptr, *ClassName);
			if (Found != nullptr && Found->IsChildOf(UWidget::StaticClass()))
			{
				return Found;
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
		bool bImported = false;
		if (Value->Type == EJson::Object || Value->Type == EJson::Array)
		{
			// Struct and container properties do not take JSON through ImportText, so the
			// JsonUtilities converter is used - the same conversion the Details panel drives.
			bImported = FJsonObjectConverter::JsonValueToUProperty(Value, Property, ValueData);
		}
		else
		{
			FString ImportText;
			if (Value->Type == EJson::String)
			{
				ImportText = Value->AsString();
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
			ApplyPaddingKey(Canvas, SlotProps, OutFailures);
			ApplyAlignmentKeys(Canvas, SlotProps, OutFailures);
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
	UWidget* ParentWidget = nullptr;
	UWidget* RootWidget = WidgetBP->WidgetTree->RootWidget.Get();
	const bool bExplicitParent = Payload->TryGetStringField(TEXT("parent"), ParentName) && !ParentName.IsEmpty();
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
			Fail(Result, TEXT("added"), CodeSlotMismatch, FString::Printf(TEXT("Parent widget '%s' is not a panel widget and cannot hold children"), *ParentName));
			return Result;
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
	if (RootWidget == nullptr && !bExplicitParent)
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
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("path"), AssetPath)
			&& !Payload->TryGetStringField(TEXT("assetPath"), AssetPath)) || AssetPath.IsEmpty()
		|| !Payload->TryGetStringField(TEXT("widget"), WidgetName) || WidgetName.IsEmpty()
		|| !Payload->TryGetStringField(TEXT("property"), PropertyName) || PropertyName.IsEmpty())
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("code"), CodeInvalidValue);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: path, widget (widget whose panel slot is edited), property (slot attribute in the IR vocabulary), value"));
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

	// One key through the same table the create path uses, so a slot attribute cannot be
	// accepted at creation and refused as a patch, or the other way round.
	TSharedRef<FJsonObject> Single = MakeShared<FJsonObject>();
	Single->SetField(PropertyName, Payload->TryGetField(TEXT("value")));
	TArray<FString> Failures;
	ApplySlotProperties(Slot, Single, Failures);

	if (Failures.Num() > 0)
	{
		Result->SetBoolField(TEXT("set"), false);
		const FString& First = Failures[0];
		const int32 Split = First.FindChar(':');
		Result->SetStringField(TEXT("code"), Split > 0 ? First.Left(Split) : FString(CodeSlotMismatch));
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
		