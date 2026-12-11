// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// UMG domain IR handlers: widget_blueprint and widget_animation.
//
// widget_animation is kept in this domain because a widget animation is not a standalone asset:
// the engine stores it as a UWidgetAnimation subobject of the UWidgetBlueprint (Outer = the
// blueprint, appended to its Animations array, with a UMovieScene subobject of its own), so every
// create, resize and delete of one resolves its host first - see CreateAnimationInHost. It is a
// UMovieSceneSequence, never a UBlueprint, which is why the registry's asset-type guard treats it
// separately from the blueprint family.
//
// Enhanced Input (input_action / input_mapping_context) is NOT handled here, even
// though earlier revisions of this comment claimed it: the DSL has translators for
// those two asset types and the bridge has create_input_action /
// create_input_mapping_context commands, but no IR handler ever registered the asset
// types, so apply_asset_ir with either type reaches the registry's "no handler" path.
// That gap is reported rather than papered over here.

#include "ForgeMindIRGeneric.h"

#include "ForgeMindBlueprintUtils.h"
#include "ForgeMindBridgeClient.h"
#include "ForgeMindGraphLayout.h"

#include "Blueprint/UserWidget.h"
#include "Blueprint/WidgetTree.h"
#include "Components/ContentWidget.h"
#include "Components/NamedSlotInterface.h"
#include "Components/PanelSlot.h"
#include "Components/PanelWidget.h"
#include "Components/Widget.h"
#include "Dom/JsonValue.h"
#include "Engine/Blueprint.h"
#include "Kismet2/BlueprintEditorUtils.h"
#include "MovieScene.h"
#include "UObject/UnrealType.h"
// FTextProperty is declared in its own header, which UnrealType.h does not include; the widget
// value reader below casts to it to read a Text property as the string the IR schema states.
#include "UObject/TextProperty.h"
// FText::ChangeKey / FTextKey / FTextInspector live here; the widget text is read and written as a
// whole {namespace, key, source}, not as a bare string.
#include "Internationalization/Text.h"
#include "WidgetBlueprint.h"
#include "ForgeMindGraphOps.h"

namespace
{
	FForgeMindBridgeClient* Bridge()
	{
		return FForgeMindBridgeClient::ActiveInstance();
	}

	bool BridgeBool(const TSharedPtr<FJsonObject>& Result, const TCHAR* Key)
	{
		bool bValue = false;
		return Result.IsValid() && Result->TryGetBoolField(Key, bValue) && bValue;
	}

	FString BridgeReason(const TSharedPtr<FJsonObject>& Result)
	{
		FString Reason;
		if (Result.IsValid())
		{
			Result->TryGetStringField(TEXT("reason"), Reason);
		}
		return Reason;
	}

	/**
	 * The machine-readable class the widget commands attach to every refusal. Reading it
	 * instead of the prose is what lets the domain emit PANEL_SLOT_CAPACITY_EXCEEDED,
	 * WIDGET_ALREADY_EXISTS or WIDGET_NOT_FOUND truthfully; before this the IR layer
	 * labelled every failed attach PANEL_SLOT_MISMATCH, which reported a duplicate widget
	 * name as a layout problem.
	 */
	FString BridgeCode(const TSharedPtr<FJsonObject>& Result, const TCHAR* Fallback)
	{
		FString Code;
		if (Result.IsValid() && Result->TryGetStringField(TEXT("code"), Code) && !Code.IsEmpty())
		{
			return Code;
		}
		return Fallback;
	}

	TSharedPtr<FJsonObject> MakePayload(const FString& Path)
	{
		TSharedRef<FJsonObject> Payload = MakeShared<FJsonObject>();
		Payload->SetStringField(TEXT("path"), Path);
		return Payload;
	}

	/** Appends an instance to a UObject array property (animations...). */
	bool AddObjectToArray(UObject* Owner, const FString& ArrayPropertyName, UObject* Element)
	{
		if (Owner == nullptr || Element == nullptr)
		{
			return false;
		}
		FProperty* Property = ForgeMindIR::FindProperty(Owner, ArrayPropertyName);
		FArrayProperty* ArrayProperty = CastField<FArrayProperty>(Property);
		if (ArrayProperty == nullptr)
		{
			return false;
		}
		FObjectProperty* Inner = CastField<FObjectProperty>(ArrayProperty->Inner);
		if (Inner == nullptr)
		{
			return false;
		}

		FScriptArrayHelper Helper(ArrayProperty, ArrayProperty->ContainerPtrToValuePtr<void>(Owner));
		const int32 Index = Helper.AddValue();
		Inner->SetObjectPropertyValue(Helper.GetRawPtr(Index), Element);
		return true;
	}

	/** Removes an instance from a UObject array property, keeping the order of the rest. */
	bool RemoveObjectFromArray(UObject* Owner, const FString& ArrayPropertyName, UObject* Element)
	{
		if (Owner == nullptr || Element == nullptr)
		{
			return false;
		}
		FProperty* Property = ForgeMindIR::FindProperty(Owner, ArrayPropertyName);
		FArrayProperty* ArrayProperty = CastField<FArrayProperty>(Property);
		if (ArrayProperty == nullptr)
		{
			return false;
		}
		FObjectProperty* Inner = CastField<FObjectProperty>(ArrayProperty->Inner);
		if (Inner == nullptr)
		{
			return false;
		}

		FScriptArrayHelper Helper(ArrayProperty, ArrayProperty->ContainerPtrToValuePtr<void>(Owner));
		for (int32 i = Helper.Num() - 1; i >= 0; --i)
		{
			if (Inner->GetObjectPropertyValue(Helper.GetRawPtr(i)) == Element)
			{
				Helper.RemoveValues(i);
				return true;
			}
		}
		return false;
	}

	/**
	 * The refusals that are a conclusion about one named item rather than a fault of the distribution.
	 * Each is a row of UMG IR rules.md section 6.2 whose "AI Response" says what to change about that item,
	 * and each leaves the asset in the state both channels agree on: the attribute keeps the value it
	 * already had, which is precisely what the step-by-step channel does when it refuses the same write.
	 *
	 * Deliberately absent: WIDGET_COMPILATION_FAILED, MOVIESCENE_COMPILE_FAILED, GRAPH_CREATE_FAILED,
	 * CREATE_FAILED, UPDATE_FAILED, HOST_NOT_FOUND, UNSUPPORTED_PATCH_TYPE, WIDGET_TREE_CYCLE and
	 * WIDGET_TREE_DEPTH_EXCEEDED. Those say the distribution did not produce what was asked for, so they
	 * must keep failing the step - a capability this build does not have is not a conclusion about a
	 * value, and calling it one would hide the gap the way an expected-warning would.
	 */
	bool IsItemConclusionCode(const FString& Code)
	{
		static const TSet<FString> Codes =
		{
			TEXT("INVALID_VALUE"),
			TEXT("PROPERTY_NOT_FOUND"),
			TEXT("WIDGET_NOT_FOUND"),
			TEXT("WIDGET_ALREADY_EXISTS"),
			TEXT("WIDGET_TYPE_MISMATCH"),
			TEXT("PANEL_SLOT_MISMATCH"),
			TEXT("PANEL_SLOT_CAPACITY_EXCEEDED"),
			TEXT("PANEL_SLOT_EMPTY"),
			TEXT("INVALID_SLOT_ALIGN"),
			TEXT("ANIMATION_REFERENCE_NOT_FOUND"),
		};
		return Codes.Contains(Code);
	}

	/**
	 * One decision point for where a UMG refusal belongs.
	 *
	 * In update mode the patch applier writes the result entry for the patch it is applying anyway, so
	 * the refusal only has to leave its code behind for that entry - emitting one here as well would put
	 * the same item in patchResults twice. In create mode nothing else writes it, which is the hole this
	 * closes: the refusal gets an entry of its own and no warning.
	 */
	void ReportWidgetOutcome(FIRApplyContext& Ctx, const FString& Type, const FString& Name,
		const FString& Code, const FString& Message)
	{
		if (!IsItemConclusionCode(Code))
		{
			Ctx.Warn(Code, Message);
			return;
		}
		if (Ctx.Mode == TEXT("update"))
		{
			Ctx.LastItemCode = Code;
			return;
		}
		Ctx.AddItemRefusal(Type, Name, Code, Message);
	}

	/** UMG IR rules section 8.8: the tree depth the domain accepts before refusing. */
	constexpr int32 MaxWidgetTreeDepth = 32;

	/**
	 * Keys that describe where a node sits in the tree rather than what the widget
	 * carries; they are consumed structurally and must never reach the property writer.
	 */
	const TSet<FString>& WidgetStructuralKeys()
	{
		// "slot" is structural for the property loops: it is the slot vocabulary the slot
		// channel consumes (the add command's slot payload, the slot patch, the read-back
		// shape). Letting it through as a widget property would case-insensitively match
		// UWidget's own Slot member, and the JSON object converter would then assign a
		// freshly created empty UPanelSlot over the real attached slot - the widget keeps
		// its parent but every layout attribute reads back gone. "headerContent" /
		// "bodyContent" are structural the same way: they carry whole widget subtrees that
		// are attached through SetContentForSlot (the named-content path below), never
		// through the property writer.
		static const TSet<FString> Keys = { TEXT("type"), TEXT("name"), TEXT("slots"), TEXT("child"), TEXT("slot"), TEXT("headerContent"), TEXT("bodyContent"), TEXT("widgetType"), TEXT("assetPath") };
		return Keys;
	}

	/**
	 * Writes one widget property through set_component_property and, unlike the previous
	 * version of this path, inspects the answer. The command used to be called with its
	 * result dropped on the floor while struct and object values were skipped outright, so
	 * a property that did not exist - or a value the property could not take - produced no
	 * diagnostic at all, and the IR still looked applied.
	 */
	bool SetWidgetProperty(const FString& AssetPath, const FString& WidgetName, const FString& PropertyName,
		const TSharedPtr<FJsonValue>& Value, FIRApplyContext& Ctx)
	{
		FForgeMindBridgeClient* Client = Bridge();
		if (Client == nullptr)
		{
			Ctx.Warn(TEXT("WIDGET_COMPILATION_FAILED"), TEXT("bridge client is not available"));
			return false;
		}

		TSharedPtr<FJsonObject> Payload = MakePayload(AssetPath);
		Payload->SetStringField(TEXT("component"), WidgetName);
		Payload->SetStringField(TEXT("property"), PropertyName);
		Payload->SetField(TEXT("value"), Value);

		const TSharedPtr<FJsonObject> Result = Client->HandleSetComponentProperty(Payload);
		if (BridgeBool(Result, TEXT("set")))
		{
			return true;
		}
		ReportWidgetOutcome(Ctx, TEXT("widgetProperty"),
			FString::Printf(TEXT("%s.%s"), *WidgetName, *PropertyName),
			BridgeCode(Result, TEXT("PROPERTY_NOT_FOUND")),
			FString::Printf(TEXT("widget '%s' property '%s': %s"), *WidgetName, *PropertyName, *BridgeReason(Result)));
		return false;
	}

	/** Forwards the slot object of a node to add_widget_child. */
	void AttachSlotRequests(const TSharedPtr<FJsonObject>& Node, TSharedPtr<FJsonObject>& Payload)
	{
		const TSharedPtr<FJsonObject>* Slot = nullptr;
		if (!Node.IsValid() || !Node->TryGetObjectField(TEXT("slot"), Slot) || Slot == nullptr)
		{
			return;
		}
		Payload->SetObjectField(TEXT("slot"), *Slot);
	}

	void ReportSlotFailures(const TSharedPtr<FJsonObject>& Result, const FString& WidgetName, FIRApplyContext& Ctx)
	{
		if (!Result.IsValid())
		{
			return;
		}
		const TArray<TSharedPtr<FJsonValue>>* Entries = nullptr;
		if (!Result->TryGetArrayField(TEXT("slotFailures"), Entries))
		{
			return;
		}
		for (const TSharedPtr<FJsonValue>& Entry : *Entries)
		{
			const FString Text = Entry.IsValid() ? Entry->AsString() : FString();
			// The bridge prefixes each failure with its own code, so split rather than
			// guessing: a guessed code is how every slot problem used to arrive as
			// PANEL_SLOT_MISMATCH.
			int32 Split = 0;
			if (Text.FindChar(TEXT(':'), Split) && Split > 0)
			{
				ReportWidgetOutcome(Ctx, TEXT("slot"), WidgetName,
					Text.Left(Split).TrimStart(), Text.Right(Text.Len() - Split - 1).TrimStart());
			}
			else
			{
				ReportWidgetOutcome(Ctx, TEXT("slot"), WidgetName, TEXT("PANEL_SLOT_MISMATCH"),
					FString::Printf(TEXT("widget '%s' slot: %s"), *WidgetName, *Text));
			}
		}
	}

	// The IR states a panel child as one slot object whose attributes sit beside the "widget" key
	// ({"sizeRule":..., "sizeValue":..., "widget":{...}}), not inside a "slot" sub-object. The add
	// command takes a whole slot at once, which is also the only way a box size can be written at all
	// (sizeRule and sizeValue must arrive as a pair), so the attributes are collected here and handed
	// to the child's add payload. Reading only Node["slot"] dropped every one of them: the asset came
	// back holding the slot class defaults - UHorizontalBoxSlot's constructor is
	// FSlateChildSize(ESlateSizeRule::Automatic), i.e. Automatic with weight 1 - while the IR had asked
	// for something else, and nothing reported the loss.
	TSharedPtr<FJsonObject> SlotAttributesOf(const TSharedPtr<FJsonObject>& SlotObject)
	{
		TSharedPtr<FJsonObject> Attributes = MakeShared<FJsonObject>();
		if (!SlotObject.IsValid())
		{
			return Attributes;
		}
		for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : SlotObject->Values)
		{
			if (Pair.Key != TEXT("widget"))
			{
				Attributes->SetField(Pair.Key, Pair.Value);
			}
		}
		return Attributes;
	}

	/** Recursively materializes one widgetTree node. */
	bool BuildWidgetNode(const FString& AssetPath, const TSharedPtr<FJsonObject>& Node, const FString& ParentName,
		FIRApplyContext& Ctx, int32& OutWidgetCount, int32 Depth,
		const TSharedPtr<FJsonObject>& SlotAttributes = nullptr,
		const FString& ContentSlot = FString())
	{
		if (!Node.IsValid())
		{
			return false;
		}
		if (Depth > MaxWidgetTreeDepth)
		{
			// UMG IR rules section 8.8. Reaching this from an authored IR means the tree
			// is deeper than the designer can navigate; refusing is what keeps the read
			// path from walking into an unbounded structure.
			Ctx.Warn(TEXT("WIDGET_TREE_DEPTH_EXCEEDED"),
				FString::Printf(TEXT("widget tree depth %d exceeds the supported limit %d"), Depth, MaxWidgetTreeDepth));
			return false;
		}

		FString Type, Name;
		Node->TryGetStringField(TEXT("type"), Type);
		if (Type.IsEmpty())
		{
			Node->TryGetStringField(TEXT("widgetType"), Type);
		}
		Node->TryGetStringField(TEXT("name"), Name);
		if (Type.IsEmpty() || Name.IsEmpty())
		{
			// Stays a warning even though INVALID_VALUE is normally an item conclusion: a node that names
			// neither a type nor itself has no item to attribute the refusal to, and the rest of the tree
			// cannot be placed under an anonymous parent.
			Ctx.Warn(TEXT("INVALID_VALUE"), TEXT("widget tree node missing type or name"));
			return false;
		}

		FForgeMindBridgeClient* Client = Bridge();
		if (Client == nullptr)
		{
			Ctx.Warn(TEXT("WIDGET_COMPILATION_FAILED"), TEXT("bridge client is not available"));
			return false;
		}

		FString AssetReference;
		Node->TryGetStringField(TEXT("assetPath"), AssetReference);
		const bool bReference = Type == TEXT("WidgetBlueprintReference") && !AssetReference.IsEmpty();
		const FString ClassName = bReference ? AssetReference : Type;

		// A reference asset that points back at the asset being built would instantiate
		// itself: UMG IR rules section 8.10 permits cross-blueprint references, and the
		// self case is the cycle the domain has to name.
		if (bReference && ForgeMindIR::NormalizePath(AssetReference) == ForgeMindIR::NormalizePath(AssetPath))
		{
			Ctx.Warn(TEXT("WIDGET_TREE_CYCLE"),
				FString::Printf(TEXT("widget '%s' references the widget blueprint it lives in (%s)"), *Name, *AssetReference));
			return false;
		}

		TSharedPtr<FJsonObject> Payload = MakePayload(AssetPath);
		Payload->SetStringField(TEXT("class"), ClassName);
		Payload->SetStringField(TEXT("name"), Name);
		if (!ParentName.IsEmpty())
		{
			Payload->SetStringField(TEXT("parent"), ParentName);
		}
		if (!ContentSlot.IsEmpty())
		{
			// Named-content host attach (ExpandableArea and friends): the widget goes into the
			// named slot the caller picked instead of into a panel child list.
			Payload->SetStringField(TEXT("contentSlot"), ContentSlot);
		}
		Payload->SetBoolField(TEXT("promote"), true);
		AttachSlotRequests(Node, Payload);
		if (SlotAttributes.IsValid() && SlotAttributes->Values.Num() > 0)
		{
			// A node may also carry its own "slot" object (patch-shaped IR). Both are merged into the
			// one object the add command applies, with the attributes stated beside the widget winning
			// for the keys they name, so neither spelling loses the other's keys.
			TSharedPtr<FJsonObject> Merged = MakeShared<FJsonObject>();
			const TSharedPtr<FJsonObject>* Stated = nullptr;
			if (Payload->TryGetObjectField(TEXT("slot"), Stated) && Stated != nullptr)
			{
				for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : (*Stated)->Values)
				{
					Merged->SetField(Pair.Key, Pair.Value);
				}
			}
			for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : SlotAttributes->Values)
			{
				Merged->SetField(Pair.Key, Pair.Value);
			}
			Payload->SetObjectField(TEXT("slot"), Merged);
		}

		const TSharedPtr<FJsonObject> Result = Client->HandleAddWidgetChild(Payload);
		if (!BridgeBool(Result, TEXT("added")))
		{
			// Capacity and slot-class refusals are conclusions about this one widget: the panel it asked
			// to sit in cannot hold it, and every other node in the distribution is unaffected. That is the
			// partial-success semantics of UMG IR rules.md section 4.5, which a warning contradicted by
			// failing the whole distribution.
			ReportWidgetOutcome(Ctx, TEXT("widget"), Name, BridgeCode(Result, TEXT("PANEL_SLOT_MISMATCH")),
				FString::Printf(TEXT("widget '%s' (type=%s) was not added: %s"), *Name, *ClassName, *BridgeReason(Result)));
			return false;
		}
		++OutWidgetCount;
		ReportSlotFailures(Result, Name, Ctx);

		// The widget's own properties are deliberately NOT written here: they are applied after this
		// node's children exist, at the bottom of this function. See the note there.

		bool bAllChildrenOk = true;

		// Panel children ("slots": [{ widget: {...}, ...slot attributes... }]).
		const TArray<TSharedPtr<FJsonValue>>* Slots = nullptr;
		if (Node->TryGetArrayField(TEXT("slots"), Slots))
		{
			for (const TSharedPtr<FJsonValue>& SlotValue : *Slots)
			{
				const TSharedPtr<FJsonObject> Slot = SlotValue->AsObject();
				if (!Slot.IsValid())
				{
					continue;
				}
				const TSharedPtr<FJsonObject>* ChildPtr = nullptr;
				Slot->TryGetObjectField(TEXT("widget"), ChildPtr);
				const TSharedPtr<FJsonObject> Child = ChildPtr ? *ChildPtr : nullptr;
				if (!Child.IsValid())
				{
					// Owner ruling (2026-11-21): an empty slot is refused on every panel type alike.
					// UMG has no empty-slot structure - UPanelWidget::Slots holds child widgets and
					// AddChild creates one slot per child (PanelWidget.h) - so a slot without a widget
					// describes nothing the engine can hold. The former section 8.9 "deliberate
					// placeholder, skip silently" semantics is revoked; this loop is shared by every
					// panel type, so the refusal is uniform by construction.
					bAllChildrenOk = false;
					ReportWidgetOutcome(Ctx, TEXT("slot"), Name, TEXT("PANEL_SLOT_EMPTY"),
						FString::Printf(TEXT("panel '%s' carries a slot without a widget: UMG has no empty-slot structure, so an empty slot is refused on every panel type"), *Name));
					continue;
				}
				bAllChildrenOk &= BuildWidgetNode(AssetPath, Child, Name, Ctx, OutWidgetCount, Depth + 1,
					SlotAttributesOf(Slot));
			}
		}

		// Single-content widgets ("child": {...}).
		const TSharedPtr<FJsonObject>* ChildPtr = nullptr;
		Node->TryGetObjectField(TEXT("child"), ChildPtr);
		if (ChildPtr != nullptr && (*ChildPtr).IsValid())
		{
			bAllChildrenOk &= BuildWidgetNode(AssetPath, *ChildPtr, Name, Ctx, OutWidgetCount, Depth + 1);
		}

		// Named-content hosts ("headerContent" / "bodyContent": {...}): each key carries a
		// whole widget subtree that is attached through SetContentForSlot, not through a
		// panel slot. The IR key maps to the engine's slot name ("headerContent" -> Header,
		// "bodyContent" -> Body) and the subtree goes through the same build funnel with
		// that slot named, so the host, its named content and the named content's own
		// subtree are all materialised in one declaration order - header before body, the
		// order the designer authors them in.
		for (const TPair<FString, FString>& NamedKey : TArray<TPair<FString, FString>>
		{
			{ TEXT("headerContent"), TEXT("Header") },
			{ TEXT("bodyContent"), TEXT("Body") },
		})
		{
			const TSharedPtr<FJsonObject>* Subtree = nullptr;
			if (!Node->TryGetObjectField(NamedKey.Key, Subtree) || Subtree == nullptr || !Subtree->IsValid())
			{
				continue;
			}
			bAllChildrenOk &= BuildWidgetNode(AssetPath, *Subtree, Name, Ctx, OutWidgetCount, Depth + 1,
				nullptr, NamedKey.Value);
		}

		// Per-widget properties, applied once the subtree this node owns is materialised.
		//
		// Writing them straight after the widget was added lost values that the engine normalises in
		// PostEditChangeProperty against the very children the IR had not created yet. Measured, not
		// assumed: UWidgetSwitcher::PostEditChangeProperty (WidgetSwitcher.cpp:160-165) runs
		// activeWidgetIndex = Clamp(ActiveWidgetIndex, 0, Max(0, Slots.Num() - 1)), so authoring
		// activeWidgetIndex 1 on an empty switcher stored 1 and immediately reset it to 0 - and no later
		// AddChild restores it. The mis-touch comparison caught it as a cross-channel difference
		// ($.widgetTree[0].activeWidgetIndex baseline=1 actual=0, Umg_Switch1_A vs Umg_Switch1_B,
		// TestRuns/20261121_2322): the step-by-step side adds the pages before setting the index, the IR
		// side authored the index into the node that was still childless. The engine refuses no value
		// here, which is why neither a warning nor an item conclusion reported it.
		//
		// Applying after the children keeps one pass and makes the IR channel perform the same operations
		// in the order a person uses in the designer, which is what the A/B grouping is for: same actions,
		// same result.
		//
		// Object and array values are not skipped either: a struct property (renderTransform, a brush, a
		// font info) goes through the same converter the Details panel uses, and every refusal comes back
		// under the command's own code - as an item conclusion for a bad value, as a warning for a fault.
		//
		// An inline widget reference (toolTipWidget carrying a whole subtree JSON) is the one object
		// property that cannot go through the converter: a widget pointer is not buildable from a JSON
		// object. The subtree is materialised as a real tree widget under this widget first - the
		// designer's inline-widget spelling - and the property then points at it by name, which the
		// object-reference writer resolves inside the same tree.
		for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Node->Values)
		{
			if (WidgetStructuralKeys().Contains(Pair.Key))
			{
				continue;
			}
			if (Pair.Key == TEXT("toolTipWidget") && Pair.Value->Type == EJson::Object)
			{
				const TSharedPtr<FJsonObject> InlineSubtree = Pair.Value->AsObject();
				if (!InlineSubtree.IsValid() || !BuildWidgetNode(AssetPath, InlineSubtree, Name, Ctx, OutWidgetCount, Depth + 1))
				{
					bAllChildrenOk = false;
					continue;
				}
				FString InlineName;
				InlineSubtree->TryGetStringField(TEXT("name"), InlineName);
				if (!InlineName.IsEmpty())
				{
					SetWidgetProperty(AssetPath, Name, TEXT("toolTipWidget"),
						MakeShared<FJsonValueString>(InlineName), Ctx);
				}
				continue;
			}
			SetWidgetProperty(AssetPath, Name, Pair.Key, Pair.Value, Ctx);
		}

		return bAllChildrenOk;
	}

	// ---- Read side: the symmetric export --------------------------------------
	//
	// The previous Read emitted a flat list of {type, name} per widget, which broke the
	// domain's own read-modify-write promise (UMG IR rules section 7): an IR read back
	// from the editor could not be fed to update, and a baseline taken from it would only
	// ever freeze widget names. The tree is now walked structurally, with the properties
	// and slot attributes the writer accepts.

	/** Properties that describe ownership or the tree, never authored through the IR. */
	bool IsStructuralWidgetProperty(const FString& Name)
	{
		static const TSet<FString> Skipped = {
			TEXT("Name"), TEXT("Outer"), TEXT("Class"), TEXT("Slot"), TEXT("Parent"),
			TEXT("Children"), TEXT("bIsVariable"), TEXT("SlateClass"), TEXT("Widgets"),
			TEXT("ChildSlots"), TEXT("GeneratedClass"), TEXT("Template"), TEXT("Skeleton"),
			TEXT("bHasScriptImplementedTick"), TEXT("bHasScriptImplementedPaint"),
			TEXT("Navigation"), TEXT("bCookedFrom")
		};
		return Skipped.Contains(Name);
	}

	// Widget-domain reading for the three shapes the shared IR reader does not model.
	// ForgeMindIR::GetProperty falls back to ExportTextItem for anything outside its own set, which
	// for a widget turns FText into a localization expression and a string array into "(A,B,C)".
	// Neither is the shape UMG IR rules section 2.4 states - text is a string, the option list is an
	// array - and neither is what the DSL writes, so the read side would not round-trip its own write.
	// These three are read here in the schema's shape; every other type keeps using the shared reader,
	// so no other domain's spelling changes with this.
	TSharedPtr<FJsonValue> WidgetPropertyValue(const FProperty* Property, const void* Data)
	{
		if (const FTextProperty* Text = CastField<FTextProperty>(Property))
		{
			// Read the text back in the same shape it is authored: namespace, key and source string.
			// Emitting only the display string would drop the identity a translation attaches to, and
			// feeding that back through update would then be refused by the writer - the read side has
			// to round-trip what the write side requires.
			const FText Value = Text->GetPropertyValue(Data);
			TSharedRef<FJsonObject> Out = MakeShared<FJsonObject>();
			Out->SetStringField(TEXT("namespace"), FTextInspector::GetNamespace(Value).Get(TEXT("")));
			Out->SetStringField(TEXT("key"), FTextInspector::GetKey(Value).Get(TEXT("")));
			// The source string lives on the inspector, not on FText itself (FText::GetSourceString is a
			// member of the text history, not of the text). It is absent for a text with no source
			// history, so fall back to the display string rather than emitting nothing.
			const FString* Source = FTextInspector::GetSourceString(Value);
			Out->SetStringField(TEXT("source"), Source != nullptr ? *Source : Value.ToString());
			return MakeShared<FJsonValueObject>(Out);
		}
		if (const FStrProperty* Str = CastField<FStrProperty>(Property))
		{
			return MakeShared<FJsonValueString>(Str->GetPropertyValue(Data));
		}
		if (const FArrayProperty* Array = CastField<FArrayProperty>(Property))
		{
			FScriptArrayHelper Helper(Array, Data);
			TArray<TSharedPtr<FJsonValue>> Items;
			for (int32 Index = 0; Index < Helper.Num(); ++Index)
			{
				const void* Element = Helper.GetRawPtr(Index);
				if (const FStrProperty* ElementStr = CastField<FStrProperty>(Array->Inner))
				{
					Items.Add(MakeShared<FJsonValueString>(ElementStr->GetPropertyValue(Element)));
				}
				else if (const FObjectProperty* ElementObject = CastField<FObjectProperty>(Array->Inner))
				{
					const UObject* Referenced = ElementObject->GetObjectPropertyValue(Element);
					Items.Add(MakeShared<FJsonValueString>(Referenced != nullptr ? Referenced->GetPathName() : FString()));
				}
				else
				{
					FString Exported;
					Array->Inner->ExportTextItem(Exported, Element, nullptr, nullptr, PPF_None);
					Items.Add(MakeShared<FJsonValueString>(Exported));
				}
			}
			return MakeShared<FJsonValueArray>(Items);
		}
		return nullptr;
	}

	// Always builds an object, so the promise is in the type: callers hold a TSharedRef and never
	// have to re-check an allocation that cannot be null.
	TSharedRef<FJsonObject> WidgetPropertiesToJson(UWidget* Widget)
	{
		TSharedRef<FJsonObject> Out = MakeShared<FJsonObject>();
		for (TFieldIterator<FProperty> It(Widget->GetClass()); It; ++It)
		{
			const FProperty* Property = *It;
			if (Property == nullptr || !Property->HasAnyPropertyFlags(CPF_Edit))
			{
				continue;
			}
			const FString Name = Property->GetName();
			if (IsStructuralWidgetProperty(Name))
			{
				continue;
			}
			// The widget shapes first, then the shared reader for everything else, so a value the
			// writer can set is a value the reader can produce in the same dialect.
			TSharedPtr<FJsonValue> Value = WidgetPropertyValue(Property, Property->ContainerPtrToValuePtr<void>(Widget));
			if (!Value.IsValid())
			{
				Value = ForgeMindIR::GetProperty(Widget, Name);
			}
			if (Value.IsValid())
			{
				FString Key = Name;
				if (!Key.IsEmpty())
				{
					Key[0] = FChar::ToLower(Key[0]);
				}
				Out->SetField(Key, Value);
			}
		}
		return Out;
	}

	TSharedPtr<FJsonObject> ReadWidgetNode(UWidget* Widget)
	{
		if (Widget == nullptr)
		{
			return nullptr;
		}

		TSharedRef<FJsonObject> Node = WidgetPropertiesToJson(Widget);
		// A child that is itself an instance of another widget blueprint is UMG IR rules section 8.10's
		// cross-blueprint reference, and it has to read back as the shape the write side accepts: the
		// referenced asset's path. Its generated class lives in that asset's own package, so the package
		// name is exactly the assetPath that was authored - no guessing, no string surgery on a _C suffix.
		// Reading it as a bare class name instead would make a reference authorable but unobservable, and
		// would leave the two channels disagreeing on the one field the question asks about.
		//
		// Nothing below descends into the referenced tree: UUserWidget is neither UPanelWidget nor
		// UContentWidget, so the node stays without slots/child, which is what section 8.10 states (the
		// referenced tree is instantiated at runtime, not copied here).
		UClass* WidgetClass = Widget->GetClass();
		if (Widget->IsA<UUserWidget>() && WidgetClass->HasAnyClassFlags(CLASS_CompiledFromBlueprint))
		{
			Node->SetStringField(TEXT("type"), TEXT("WidgetBlueprintReference"));
			if (const UPackage* AssetPackage = WidgetClass->GetPackage())
			{
				Node->SetStringField(TEXT("assetPath"), AssetPackage->GetName());
			}
		}
		else
		{
			Node->SetStringField(TEXT("type"), WidgetClass->GetName());
			// The engine prefix-free class name is what the IR vocabulary uses ("TextBlock"),
			// so the value stays directly feedable back into update.
		}
		Node->SetStringField(TEXT("name"), Widget->GetName());

		if (Widget->Slot != nullptr)
		{
			if (const TSharedPtr<FJsonObject> SlotJson = ForgeMindBlueprintUtils::SlotPropertiesToJson(Widget->Slot))
			{
				Node->SetObjectField(TEXT("slot"), SlotJson);
			}
		}

		if (const UContentWidget* Content = Cast<UContentWidget>(Widget))
		{
			if (UPanelSlot* ChildSlot = const_cast<UContentWidget*>(Content)->GetContentSlot())
			{
				if (UWidget* Child = ChildSlot->Content.Get())
				{
					if (const TSharedPtr<FJsonObject> ChildJson = ReadWidgetNode(Child))
					{
						Node->SetObjectField(TEXT("child"), ChildJson);
					}
				}
			}
		}

		if (UPanelWidget* Panel = Cast<UPanelWidget>(Widget))
		{
			TArray<TSharedPtr<FJsonValue>> Slots;
			// UPanelWidget::Slots is protected; GetSlots() is the public accessor of the same array,
			// in declaration order, which is what the IR tree relies on.
			for (UPanelSlot* Slot : Panel->GetSlots())
			{
				if (Slot == nullptr)
				{
					continue;
				}
				TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
				if (const TSharedPtr<FJsonObject> SlotJson = ForgeMindBlueprintUtils::SlotPropertiesToJson(Slot))
				{
					for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : SlotJson->Values)
					{
						Entry->SetField(Pair.Key, Pair.Value);
					}
				}
				if (Slot->Content != nullptr && Slot->Content != Widget)
				{
					if (const TSharedPtr<FJsonObject> ChildJson = ReadWidgetNode(Slot->Content))
					{
						Entry->SetObjectField(TEXT("widget"), ChildJson);
					}
				}
				Slots.Add(MakeShared<FJsonValueObject>(Entry));
			}
			// Only panels carry a slots array; leaves would round-trip an empty one as an
			// authored request to clear children.
			if (Slots.Num() > 0)
			{
				Node->SetArrayField(TEXT("slots"), Slots);
			}
		}

		// Named-content hosts (ExpandableArea and friends): their content hangs off named
		// slots reached through INamedSlotInterface, not off the panel child list, so the
		// walk above never sees it. It reads back under the same IR keys the DSL writes
		// ("Header" -> headerContent, "Body" -> bodyContent), keeping the round trip in one
		// shape - a read that invents a different spelling than the write consumes is what
		// breaks a read-modify-write round trip.
		if (INamedSlotInterface* NamedHost = Cast<INamedSlotInterface>(Widget))
		{
			TArray<FName> SlotNames;
			NamedHost->GetSlotNames(SlotNames);
			for (const FName& SlotName : SlotNames)
			{
				UWidget* SlotContent = NamedHost->GetContentForSlot(SlotName);
				if (SlotContent == nullptr || SlotContent == Widget)
				{
					continue;
				}
				if (const TSharedPtr<FJsonObject> ContentJson = ReadWidgetNode(SlotContent))
				{
					FString Key = SlotName.ToString().ToLower();
					Key += TEXT("Content");
					Node->SetObjectField(Key, ContentJson);
				}
			}
		}

		return Node;
	}

	/** Finds a widget by name in an asset's tree, the matching key of every patch. */
	UWidget* FindWidgetInAsset(UObject* Asset, const FString& Name)
	{
		UWidgetBlueprint* WidgetBP = Cast<UWidgetBlueprint>(Asset);
		if (WidgetBP == nullptr || WidgetBP->WidgetTree == nullptr || Name.IsEmpty())
		{
			return nullptr;
		}
		return WidgetBP->WidgetTree->FindWidget(FName(*Name));
	}

	/**
	 * Resets one property to the value the class default object carries, which is what a
	 * delete patch on a property means (UMG IR rules section 3.3: { "type":
	 * "widgetProperty", "name": "OldText", "delete": true }). Copying from the CDO is the
	 * same operation the editor's "Reset to Default" arrow performs.
	 */
	bool ResetPropertyToDefault(UObject* Target, const FString& PropertyName, FString& OutReason)
	{
		if (Target == nullptr)
		{
			OutReason = TEXT("no object to reset on");
			return false;
		}
		FProperty* Property = ForgeMindIR::FindProperty(Target, PropertyName);
		if (Property == nullptr)
		{
			OutReason = FString::Printf(TEXT("property '%s' not found on %s"), *PropertyName, *Target->GetClass()->GetName());
			return false;
		}
		UClass* Class = Target->GetClass();
		UObject* CDO = Class->GetDefaultObject(false);
		if (CDO == nullptr)
		{
			OutReason = FString::Printf(TEXT("no class default object for %s"), *Class->GetName());
			return false;
		}
		Property->CopyCompleteValue(Property->ContainerPtrToValuePtr<void>(Target),
			Property->ContainerPtrToValuePtr<void>(CDO));
		return true;
	}

	/** Reads one numeric field of a JSON object; false when absent or not a number. */
	bool ReadJsonNumber(const TSharedPtr<FJsonObject>& Object, const FString& Key, double& Out);

	/** Frame rate of a widget animation, defaulting to the designer's own 20 fps. */
	FFrameRate AnimationRate(const TSharedPtr<FJsonObject>& Definition)
	{
		int32 Numerator = 20, Denominator = 1;
		if (Definition.IsValid())
		{
			const TSharedPtr<FJsonObject>* Rate = nullptr;
			if (Definition->TryGetObjectField(TEXT("frameRate"), Rate) && Rate != nullptr)
			{
				double Value = 0.0;
				if (ReadJsonNumber(*Rate, TEXT("numerator"), Value))
				{
					Numerator = static_cast<int32>(Value);
				}
				if (ReadJsonNumber(*Rate, TEXT("denominator"), Value))
				{
					Denominator = static_cast<int32>(Value);
				}
			}
			else
			{
				double Value = 0.0;
				if (ReadJsonNumber(Definition, TEXT("frameRate"), Value) && Value > 0.0)
				{
					Numerator = static_cast<int32>(Value);
					Denominator = 1;
				}
			}
		}
		if (Numerator <= 0 || Denominator <= 0)
		{
			Numerator = 20;
			Denominator = 1;
		}
		return FFrameRate(Numerator, Denominator);
	}

	bool ReadJsonNumber(const TSharedPtr<FJsonObject>& Object, const FString& Key, double& Out)
	{
		if (!Object.IsValid())
		{
			return false;
		}
		// 5.0's FJsonObject::TryGetField returns the value handle by value, not a pointer to the
		// stored member, so the result is a TSharedPtr<FJsonValue> rather than one of those addresses.
		const TSharedPtr<FJsonValue> Value = Object->TryGetField(Key);
		if (!Value.IsValid() || Value->Type != EJson::Number)
		{
			return false;
		}
		Out = Value->AsNumber();
		return true;
	}

	/**
	 * Sizes an animation's MovieScene from IR data (length in seconds, frameRate).
	 *
	 * The display rate defaults to 20 fps because that is what the designer writes for a new
	 * animation (AnimationTabSummoner.cpp L571: SetDisplayRate(FFrameRate(20, 1))) - the engine
	 * comment there records it as the old USequencerSettings default. Getting this wrong would
	 * make every authored length disagree with the editor's own reading of the same asset.
	 */
	bool SizeAnimation(UWidgetAnimation* Animation, const TSharedPtr<FJsonObject>& Data, FIRApplyContext& Ctx)
	{
		UMovieScene* Scene = Animation != nullptr ? Animation->GetMovieScene() : nullptr;
		if (Scene == nullptr)
		{
			Ctx.Warn(TEXT("MOVIESCENE_COMPILE_FAILED"),
				FString::Printf(TEXT("widget animation '%s' has no MovieScene to size"),
					Animation != nullptr ? *Animation->GetName() : TEXT("(null)")));
			return false;
		}

		const FFrameRate Rate = AnimationRate(Data);
		Scene->SetDisplayRate(Rate);

		double Length = 1.0;
		if (Data.IsValid())
		{
			ReadJsonNumber(Data, TEXT("length"), Length);
		}
		if (Length < 0.0)
		{
			// A clamp is the "corrected" conclusion of UMG IR rules section 6.1's per-item outcomes, not a
			// fault: the animation exists and its length is the closest value the engine accepts. Reported
			// as an item so the caller sees it, but the asset is right - which is why raising a warning here
			// used to make a valid distribution look failed.
			ReportWidgetOutcome(Ctx, TEXT("animation"), Animation != nullptr ? Animation->GetName() : FString(),
				TEXT("INVALID_VALUE"), FString::Printf(TEXT("negative animation length %f clamped to 0"), Length));
			Length = 0.0;
		}
		// Playback range frames are in the MovieScene's tick resolution, not its display rate:
		// AnimationTabSummoner.cpp L573-577 converts seconds with GetTickResolution() and then
		// mirrors the same span into the editor's WorkStart/WorkEnd, which is what the UMG
		// animation editor displays as the start/end points.
		const FFrameRate TickRate = Scene->GetTickResolution();
		const FFrameNumber Duration = TickRate.AsFrameNumber(Length);
		Scene->SetPlaybackRange(TRange<FFrameNumber>(FFrameNumber(0), Duration));
		FMovieSceneEditorData& EditorData = Scene->GetEditorData();
		EditorData.WorkStart = 0.0;
		EditorData.WorkEnd = Length;
		return true;
	}

	/**
	 * Creates, or reuses, a widget animation inside the Widget Blueprint that owns it.
	 *
	 * The engine never makes UWidgetAnimation a standalone package: the designer's New Animation
	 * action constructs it with the UWidgetBlueprint as Outer and then gives it a UMovieScene
	 * subobject of its own - the constructor leaves MovieScene null (WidgetAnimation.cpp L22-28),
	 * so nothing can be sized until that subobject exists (AnimationTabSummoner.cpp L553-575).
	 * An IR create that opened its own package would produce an animation the blueprint cannot
	 * see at all, which is why both doors into animation data - assetType=widget_animation and the
	 * blueprint's own animations array - come through this one function.
	 *
	 * Names are checked the way the designer checks them (VerifyAnimationRename): animations live in
	 * the blueprint's own name space, so a name already used by another animation or by a widget in
	 * the tree is refused rather than quietly shadowed.
	 */
	UWidgetAnimation* CreateAnimationInHost(UWidgetBlueprint* Host, const FString& Name,
		const TSharedPtr<FJsonObject>& Data, FIRApplyContext& Ctx)
	{
		if (Host == nullptr)
		{
			Ctx.Warn(TEXT("HOST_NOT_FOUND"),
				TEXT("a widget animation is UMG data inside a widget blueprint and cannot stand on its own; no host resolved"));
			return nullptr;
		}
		if (Name.IsEmpty())
		{
			Ctx.Warn(TEXT("INVALID_VALUE"), TEXT("a widget animation needs a name; the blueprint addresses it by name"));
			return nullptr;
		}
#if WITH_EDITORONLY_DATA
		for (UWidgetAnimation* Existing : Host->Animations)
		{
			if (Existing != nullptr && Existing->GetName() == Name)
			{
				// Already present: re-sized instead of duplicated.
				SizeAnimation(Existing, Data, Ctx);
				return Existing;
			}
		}
#endif
		if (Host->WidgetTree != nullptr && Host->WidgetTree->FindWidget(FName(*Name)) != nullptr)
		{
			ReportWidgetOutcome(Ctx, TEXT("animation"), Name, TEXT("WIDGET_ALREADY_EXISTS"),
				FString::Printf(TEXT("'%s' is already a widget in the tree of %s; an animation cannot take that name"),
					*Name, *Host->GetName()));
			return nullptr;
		}

		UWidgetAnimation* Animation = NewObject<UWidgetAnimation>(Host, FName(*Name), RF_Transactional);
		if (Animation == nullptr)
		{
			Ctx.Warn(TEXT("CREATE_FAILED"), FString::Printf(TEXT("the UWidgetAnimation '%s' could not be created inside %s"),
				*Name, *Host->GetName()));
			return nullptr;
		}
#if WITH_EDITOR
		Animation->SetDisplayLabel(Name);
#endif
#if WITH_EDITORONLY_DATA
		UMovieScene* Scene = NewObject<UMovieScene>(Animation, FName(*Name), RF_Transactional);
		Animation->MovieScene = Scene;
		// The designer appends the new object to this editor-only array right after sizing the
		// scene (AnimationTabSummoner.cpp L553-575); the same order keeps the asset what the
		// editor would have produced.
		Host->Animations.Add(Animation);
#endif
		SizeAnimation(Animation, Data, Ctx);
		Host->MarkPackageDirty();
		FBlueprintEditorUtils::MarkBlueprintAsStructurallyModified(Host);
		return Animation;
	}
}

class FWidgetIRHandler : public IIRHandler
{
public:
	void GetAssetTypes(TArray<FString>& OutAssetTypes) const override
	{
		OutAssetTypes = { TEXT("widget_blueprint"), TEXT("widget_animation") };
	}

	UObject* Create(FIRApplyContext& Ctx) override;
	bool Update(UObject* Asset, FIRApplyContext& Ctx) override;
	bool DeleteAsset(FIRApplyContext& Ctx) override;
	TSharedPtr<FJsonObject> Read(UObject* Asset, FIRApplyContext& Ctx) override;
	bool CompileAsset(UObject* Asset, FIRApplyContext& Ctx) override;

private:
	UObject* CreateAnimation(FIRApplyContext& Ctx);
	void ApplyGraphs(FIRApplyContext& Ctx);
	bool ApplyWidgetPatch(UObject* Asset, const TSharedPtr<FJsonObject>& Patch, FIRApplyContext& Ctx, FString& OutActualOp);
	/**
	 * One subtree child of a replace patch. A replace re-states the whole subtree, so a
	 * child whose name already exists must be updated in place, not re-added:
	 * BuildWidgetNode drives the add command, whose duplicate-name check refuses it
	 * (UMG IR rules section 8.1), and a full-tree replace on an existing asset would
	 * then fail on exactly the target state it expresses. An existing child's
	 * definition node is converted to the patch shape the same judgment runs on and
	 * the recursion continues below it; a new child is added under the parent.
	 */
	bool ReplaceOrAddChild(UObject* Asset, const TSharedPtr<FJsonObject>& Node,
		const FString& ParentName, const TSharedPtr<FJsonObject>& SlotAttributes,
		FIRApplyContext& Ctx, int32& OutWidgetCount, int32 Depth);
	bool ApplyPropertyPatch(UObject* Asset, const TSharedPtr<FJsonObject>& Patch, FIRApplyContext& Ctx, FString& OutActualOp);
	bool ApplySlotPatch(UObject* Asset, const TSharedPtr<FJsonObject>& Patch, FIRApplyContext& Ctx, FString& OutActualOp);
	bool ApplyAnimationReferencePatch(const TSharedPtr<FJsonObject>& Patch, FIRApplyContext& Ctx, FString& OutActualOp);
	bool ApplyGraphPatch(const FString& GraphName, const TSharedPtr<FJsonObject>& Patch, const TCHAR* Kind, FIRApplyContext& Ctx);
};

UObject* FWidgetIRHandler::Create(FIRApplyContext& Ctx)
{
	if (Ctx.AssetType == TEXT("widget_animation"))
	{
		return CreateAnimation(Ctx);
	}

	FForgeMindBridgeClient* Client = Bridge();
	if (Client == nullptr)
	{
		Ctx.Fail(TEXT("WIDGET_COMPILATION_FAILED"), TEXT("bridge client is not available"));
		return nullptr;
	}

	FString ParentClass = TEXT("UserWidget");
	if (Ctx.Definition.IsValid())
	{
		FString Extends;
		if (Ctx.Definition->TryGetStringField(TEXT("extends"), Extends) && !Extends.IsEmpty())
		{
			ParentClass = Extends;
		}
	}

	TSharedPtr<FJsonObject> Payload = MakePayload(Ctx.Path);
	Payload->SetStringField(TEXT("parentClass"), ParentClass);
	Payload->SetStringField(TEXT("blueprintType"), TEXT("widget"));

	const TSharedPtr<FJsonObject> Created = Client->HandleCreateBlueprint(Payload);
	if (!BridgeBool(Created, TEXT("created")))
	{
		Ctx.Fail(TEXT("WIDGET_COMPILATION_FAILED"),
			FString::Printf(TEXT("failed to create widget blueprint: %s"), *BridgeReason(Created)));
		return nullptr;
	}

	int32 WidgetCount = 0;
	const TArray<TSharedPtr<FJsonValue>>* Tree = nullptr;
	if (Ctx.Definition.IsValid() && Ctx.Definition->TryGetArrayField(TEXT("widgetTree"), Tree))
	{
		for (const TSharedPtr<FJsonValue>& Value : *Tree)
		{
			BuildWidgetNode(Ctx.Path, Value->AsObject(), FString(), Ctx, WidgetCount, 1);
		}
	}

	// Animations authored from inside this blueprint (the UMG DSL's [WidgetAnimation] members that
	// carry length / frameRate) are created in the blueprint itself: a widget animation is UMG data
	// and has no package of its own. The same funnel answers assetType=widget_animation, so the two
	// doors cannot drift. They are created BEFORE the graphs: a function graph may address an
	// animation through its same-named generated variable (PlayAnimation(FadeIn), the designer's
	// own order - animation first, then the graph that uses it).
	int32 AnimationCount = 0;
	const TArray<TSharedPtr<FJsonValue>>* Authored = nullptr;
	if (Ctx.Definition.IsValid() && Ctx.Definition->TryGetArrayField(TEXT("animations"), Authored))
	{
		UWidgetBlueprint* Host = Cast<UWidgetBlueprint>(ForgeMindIR::LoadAsset(Ctx.Path));
		for (const TSharedPtr<FJsonValue>& Value : *Authored)
		{
			const TSharedPtr<FJsonObject> Entry = Value->AsObject();
			if (!Entry.IsValid())
			{
				continue;
			}
			FString AnimationName;
			Entry->TryGetStringField(TEXT("name"), AnimationName);
			if (CreateAnimationInHost(Host, AnimationName, Entry, Ctx) != nullptr)
			{
				++AnimationCount;
			}
		}
	}

	ApplyGraphs(Ctx);

	const TArray<TSharedPtr<FJsonValue>>* Refs = nullptr;
	if (Ctx.Definition.IsValid() && Ctx.Definition->TryGetArrayField(TEXT("animationReferences"), Refs))
	{
		for (const TSharedPtr<FJsonValue>& Value : *Refs)
		{
			const TSharedPtr<FJsonObject> Ref = Value->AsObject();
			if (!Ref.IsValid())
			{
				continue;
			}
			FString Name;
			Ref->TryGetStringField(TEXT("name"), Name);
			FString ActualOp;
			if (ApplyAnimationReferencePatch(Ref, Ctx, ActualOp) && ActualOp == TEXT("add"))
			{
				++AnimationCount;
			}
			else
			{
				ReportWidgetOutcome(Ctx, TEXT("animationReference"), Name, TEXT("ANIMATION_REFERENCE_NOT_FOUND"),
					FString::Printf(TEXT("widget animation reference '%s' could not be attached"), *Name));
			}
		}
	}

	// definition.bindings is applied here, after the widget tree and graphs exist: the compiler's
	// SanitizeBindings/IsBindingValid (WidgetBlueprintCompiler.cpp:739-747) needs the target widget
	// variable and function graph to be present before the binding can survive a compile.
	int32 BindingCount = 0;
	const TArray<TSharedPtr<FJsonValue>>* DefinitionBindings = nullptr;
	if (Ctx.Definition.IsValid() && Ctx.Definition->TryGetArrayField(TEXT("bindings"), DefinitionBindings))
	{
		UWidgetBlueprint* Host = Cast<UWidgetBlueprint>(ForgeMindIR::LoadAsset(Ctx.Path));
		for (const TSharedPtr<FJsonValue>& Value : *DefinitionBindings)
		{
			const TSharedPtr<FJsonObject> Entry = Value->AsObject();
			FString Reason;
			if (Entry.IsValid() && ForgeMindBlueprintUtils::ApplyWidgetFunctionBinding(Host, Entry, Reason))
			{
				++BindingCount;
			}
			else
			{
				Ctx.Warn(TEXT("BINDING_FAILED"), Reason.IsEmpty() ? TEXT("malformed binding entry") : Reason);
			}
		}
	}

	// Same automatic tidy blueprint graphs and material expressions get after a graph edit.
	// UMG graphs built from an IR definition arrive with no authored positions, so without this
	// every function/event graph opens as a pile of nodes on one spot. One pass over the
	// blueprint's own graphs keeps the create channel identical to the step channel.
	if (UWidgetBlueprint* GraphHost = Cast<UWidgetBlueprint>(ForgeMindIR::LoadAsset(Ctx.Path)))
	{
		for (UEdGraph* Graph : GraphHost->FunctionGraphs)
			FForgeMindGraphLayout::ArrangeGraph(Graph);
		for (UEdGraph* Graph : GraphHost->UbergraphPages)
			FForgeMindGraphLayout::ArrangeGraph(Graph);
		// Interface implementation graphs live only on UBlueprint::ImplementedInterfaces[].Graphs
		// (they are not in FunctionGraphs/UbergraphPages), so a widget blueprint implementing an
		// interface would otherwise keep those graphs piled up (audit finding, 2026-11-23).
		// UWidgetBlueprint has its own ImplementedInterfaces list, so go through the UBlueprint view.
		if (UBlueprint* AsBlueprint = Cast<UBlueprint>(GraphHost))
		{
			for (const FBPInterfaceDescription& Desc : AsBlueprint->ImplementedInterfaces)
			{
				for (UEdGraph* Graph : Desc.Graphs)
					FForgeMindGraphLayout::ArrangeGraph(Graph);
			}
		}
	}

	Ctx.Extra->SetNumberField(TEXT("widgetCount"), WidgetCount);
	Ctx.Extra->SetNumberField(TEXT("animationCount"), AnimationCount);
	Ctx.Extra->SetNumberField(TEXT("bindingCount"), BindingCount);
	return ForgeMindIR::LoadAsset(Ctx.Path);
}

/**
 * Creates or re-sizes a widget animation inside the Widget Blueprint that owns it.
 *
 * The engine never makes UWidgetAnimation a standalone package: the designer's New Animation
 * constructs it with the blueprint as Outer and gives it a UMovieScene subobject, because the
 * constructor leaves MovieScene null (WidgetAnimation.cpp L22-28) - see
 * AnimationTabSummoner.cpp L553-575. Going through CreateAssetInstance would therefore have
 * written a standalone .uasset the blueprint cannot reference, and the apply would still have
 * reported success. Two more engine facts from the same reading: the display rate the designer
 * writes is 20 fps (not the 30 this handler used to default to), and the duration is the
 * MovieScene's playback range - UWidgetAnimation has no reflectable SequenceLength in 5.0, so
 * writing that name could only ever answer PROPERTY_NOT_FOUND.
 *
 * The host comes from "host" when the IR names one; otherwise the request path is tried, and it
 * may address either the blueprint or the animation subobject directly.
 */
UObject* FWidgetIRHandler::CreateAnimation(FIRApplyContext& Ctx)
{
	const TSharedPtr<FJsonObject> Data = Ctx.Definition;
	FString Name;
	if (Data.IsValid())
	{
		Data->TryGetStringField(TEXT("name"), Name);
	}

	UWidgetBlueprint* Host = nullptr;
	FString HostPath;
	if (Data.IsValid() && Data->TryGetStringField(TEXT("host"), HostPath) && !HostPath.IsEmpty())
	{
		Host = Cast<UWidgetBlueprint>(ForgeMindIR::ResolveObjectPath(HostPath));
		if (Host == nullptr)
		{
			Ctx.Fail(TEXT("HOST_NOT_FOUND"),
				FString::Printf(TEXT("no widget blueprint at the given host '%s'"), *HostPath));
			return nullptr;
		}
	}
	else
	{
		UObject* Direct = ForgeMindIR::ResolveObjectPath(Ctx.Path);
		if (UWidgetAnimation* Existing = Cast<UWidgetAnimation>(Direct))
		{
			// The path already addresses an animation: create degrades to re-sizing it in place.
			if (Name.IsEmpty())
			{
				Name = Existing->GetName();
			}
			Host = Cast<UWidgetBlueprint>(Existing->GetOuter());
			UWidgetAnimation* Updated = CreateAnimationInHost(Host, Name, Data, Ctx);
			return Updated != nullptr ? Updated : Existing;
		}
		Host = Cast<UWidgetBlueprint>(Direct);
		if (Host == nullptr)
		{
			Ctx.Fail(TEXT("HOST_NOT_FOUND"),
				FString::Printf(TEXT("a widget animation is UMG data inside a widget blueprint; give \"host\" (or the blueprint's own path) plus a name, got %s"), *Ctx.Path));
			return nullptr;
		}
	}

	if (Name.IsEmpty())
	{
		// The designer's own base name for an unnamed new animation.
		// Substituted name, same reasoning as the clamp above: the animation is created and what the
		// caller has to know is which name it ended up with, not that the distribution failed.
		Name = TEXT("NewAnimation");
		ReportWidgetOutcome(Ctx, TEXT("animation"), Name, TEXT("INVALID_VALUE"),
			TEXT("no animation name given; the designer's base name 'NewAnimation' was used"));
	}

	UWidgetAnimation* Animation = CreateAnimationInHost(Host, Name, Data, Ctx);
	if (Animation == nullptr)
	{
		Ctx.Fail(TEXT("CREATE_FAILED"),
			FString::Printf(TEXT("the widget animation '%s' could not be created inside %s"), *Name, *Host->GetName()));
		return nullptr;
	}
	Ctx.Extra->SetStringField(TEXT("host"), Host->GetPathName());
	return Animation;
}

/**
 * Creates the graphs the definition names, split the way the blueprint domain splits them: a function
 * graph is created as a shell and then filled, an event graph's page already exists and its event node
 * is part of the body. Filling both is one shared engine call - ForgeMindGraphOps::ApplyGraphBody -
 * the same one the blueprint domain's definition uses, so "add a node" and "wire two pins" have exactly
 * one implementation across the two domains.
 *
 * The domain asks for more than names - the event-binding questions want the nodes and wires inside the
 * graph too - and both are now applied, through the shared engine. Until 2026-11-22 this function created
 * the shell and reported any nodes the graph carried as UNSUPPORTED_PATCH_TYPE, on the grounds that no
 * statement-to-node mapping was defined for the domain; the DSL has since lowered the four statement
 * shapes its own examples use into nodes and connections, so a graph arrives filled and the refusal would
 * be a lie rather than a disclosure. A graph whose nodes cannot be mapped still surfaces: the engine
 * reports each node it fails to create instead of dropping it quietly.
 */
void FWidgetIRHandler::ApplyGraphs(FIRApplyContext& Ctx)
{
	if (!Ctx.Definition.IsValid())
	{
		return;
	}
	const TArray<TSharedPtr<FJsonValue>>* Graphs = nullptr;
	if (!Ctx.Definition->TryGetArrayField(TEXT("graphs"), Graphs) || Graphs->Num() == 0)
	{
		return;
	}

	FForgeMindBridgeClient* Client = Bridge();
	if (Client == nullptr)
	{
		return;
	}

	int32 GraphCount = 0;
	int32 NodeCount = 0;
	int32 ConnectionCount = 0;
	for (const TSharedPtr<FJsonValue>& Entry : *Graphs)
	{
		const TSharedPtr<FJsonObject> Graph = Entry->AsObject();
		if (!Graph.IsValid())
		{
			continue;
		}
		FString Name;
		Graph->TryGetStringField(TEXT("name"), Name);
		if (Name.IsEmpty())
		{
			Ctx.Warn(TEXT("INVALID_VALUE"), TEXT("graph entry without a name; skipped"));
			continue;
		}

		// Which kind of graph this is, and why the field is read this way.
		//
		// "kind" is the primary spelling because that is what this domain's reader writes (AddGraph emits
		// graphs[].kind), and UMG IR rules §7 requires a read IR to feed back into create - a second
		// spelling would silently lose the distinction on that round trip. "type" is accepted as an alias
		// because that is what the blueprint domain's graphs carry, so IR written in that style still
		// routes correctly.
		//
		// The distinction itself is the engine's: Construct and PreConstruct are UUserWidget events
		// (UserWidget.h:447 PreConstruct, :455 Construct), not functions. Sending every graph name to
		// create_function_graph - what this loop used to do - built a *function* called Construct, and
		// opening the asset showed nothing of the kind (Umg_Gen1_A, owner report 2026-11-22). An event is
		// an event node inside the event graph page, which is how the designer states it
		// (FKismetEditorUtilities::AddDefaultEventNode, reproduced by the shared node command at
		// ForgeMindBridgeClient_BlueprintGraph.cpp:3382-3396).
		FString Kind = TEXT("function");
		if (!Graph->TryGetStringField(TEXT("kind"), Kind) || Kind.IsEmpty())
		{
			Graph->TryGetStringField(TEXT("type"), Kind);
		}
		const bool bEventGraph = Kind.Equals(TEXT("event"), ESearchCase::IgnoreCase);

		// A function graph must exist before its body can be built. An event graph does not: its page comes
		// with the asset, and the first node of its body is the event itself - so nothing is created here
		// and the body below places it.
		if (!bEventGraph)
		{
			TSharedPtr<FJsonObject> Payload = MakePayload(Ctx.Path);
			Payload->SetStringField(TEXT("name"), Name);
			bool bPure = false;
			if (Graph->TryGetBoolField(TEXT("pure"), bPure))
			{
				Payload->SetBoolField(TEXT("pure"), bPure);
			}
			const TArray<TSharedPtr<FJsonValue>>* Params = nullptr;
			if (Graph->TryGetArrayField(TEXT("inputs"), Params))
			{
				Payload->SetArrayField(TEXT("params"), *Params);
			}
			const TArray<TSharedPtr<FJsonValue>>* Returns = nullptr;
			if (Graph->TryGetArrayField(TEXT("outputs"), Returns))
			{
				Payload->SetArrayField(TEXT("outputs"), *Returns);
			}
			const TArray<TSharedPtr<FJsonValue>>* Locals = nullptr;
			if (Graph->TryGetArrayField(TEXT("locals"), Locals))
			{
				Payload->SetArrayField(TEXT("locals"), *Locals);
			}

			if (!BridgeBool(Client->HandleCreateFunctionGraph(Payload), TEXT("created")))
			{
				Ctx.Warn(TEXT("GRAPH_CREATE_FAILED"), FString::Printf(TEXT("function graph '%s' could not be created"), *Name));
				continue;
			}
			++GraphCount;
		}

		// The body - nodes then wires then deferred pin defaults - is the shared engine, the same call the
		// blueprint domain's definition makes (see ForgeMindGraphOps.h). This is the half that was missing:
		// previously any nodes a graph carried were reported UNSUPPORTED_PATCH_TYPE and dropped, which is
		// why an event node stood alone with nothing after it. The intermediate compile between the two
		// creation passes is asked for only in the event case, where custom events can appear.
		const int32 NodesBefore = NodeCount;
		ForgeMindGraphOps::ApplyGraphBody(Ctx.Path, Name, Graph, Ctx.Warnings, NodeCount, ConnectionCount, bEventGraph);

		if (bEventGraph && NodeCount > NodesBefore)
		{
			// An event graph counts as materialised once its own event node landed - the only evidence the
			// page was filled, since nothing was created for it beforehand.
			++GraphCount;
		}
	}
	Ctx.Extra->SetNumberField(TEXT("graphCount"), GraphCount);
	Ctx.Extra->SetNumberField(TEXT("graphNodeCount"), NodeCount);
	Ctx.Extra->SetNumberField(TEXT("graphConnectionCount"), ConnectionCount);
}

bool FWidgetIRHandler::ApplyAnimationReferencePatch(const TSharedPtr<FJsonObject>& Patch, FIRApplyContext& Ctx, FString& OutActualOp)
{
	FString Path = ForgeMindIR::FirstString(Patch, { TEXT("path"), TEXT("assetPath") });
	FString Name;
	Patch->TryGetStringField(TEXT("name"), Name);

	UObject* Resolved = ForgeMindIR::ResolveObjectPath(Path);
	UWidgetAnimation* Animation = Cast<UWidgetAnimation>(Resolved);
	if (Animation == nullptr)
	{
		ReportWidgetOutcome(Ctx, TEXT("animationReference"), Name.IsEmpty() ? Path : Name,
			TEXT("ANIMATION_REFERENCE_NOT_FOUND"),
			FString::Printf(TEXT("no UWidgetAnimation at '%s'%s"), *Path,
				Name.IsEmpty() ? TEXT("") : *FString::Printf(TEXT(" (reference name '%s')"), *Name)));
		OutActualOp = TEXT("failed");
		return false;
	}

	UWidgetBlueprint* WidgetBP = Cast<UWidgetBlueprint>(ForgeMindIR::LoadAsset(Ctx.Path));
	if (WidgetBP == nullptr)
	{
		Ctx.Warn(TEXT("WIDGET_NOT_FOUND"), FString::Printf(TEXT("no widget blueprint at %s to attach the animation to"), *Ctx.Path));
		OutActualOp = TEXT("failed");
		return false;
	}

#if WITH_EDITORONLY_DATA
	if (ForgeMindIR::IsDeletePatch(Patch))
	{
		// Removing by name is what the domain promises ({ "type": "animationReference",
		// "delete": true }), because an entry is identified by its reference name.
		UWidgetAnimation* Matched = nullptr;
		for (UWidgetAnimation* Candidate : WidgetBP->Animations)
		{
			if (Candidate != nullptr && (Candidate == Animation || (!Name.IsEmpty() && Candidate->GetName() == Name)))
			{
				Matched = Candidate;
				break;
			}
		}
		if (Matched == nullptr || !RemoveObjectFromArray(WidgetBP, TEXT("Animations"), Matched))
		{
			ReportWidgetOutcome(Ctx, TEXT("animationReference"), Name, TEXT("WIDGET_NOT_FOUND"),
				FString::Printf(TEXT("animation reference '%s' is not present on %s"), *Name, *Ctx.Path));
			OutActualOp = TEXT("failed");
			return false;
		}
		OutActualOp = TEXT("delete");
		return true;
	}

	for (UWidgetAnimation* Existing : WidgetBP->Animations)
	{
		if (Existing == Animation)
		{
			// Already attached: reported as replace rather than a duplicate entry, matching
			// the domain's "partial success is not rolled back" stance.
			OutActualOp = TEXT("replace");
			return true;
		}
	}
	if (!AddObjectToArray(WidgetBP, TEXT("Animations"), Animation))
	{
		Ctx.Warn(TEXT("UPDATE_FAILED"), TEXT("the Animations array of the widget blueprint could not be written"));
		OutActualOp = TEXT("failed");
		return false;
	}
	OutActualOp = TEXT("add");
	return true;
#else
	OutActualOp = TEXT("failed");
	Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"), TEXT("animation references are editor-only data and this build has no editor-only data"));
	return false;
#endif
}

bool FWidgetIRHandler::ApplyWidgetPatch(UObject* Asset, const TSharedPtr<FJsonObject>& Patch, FIRApplyContext& Ctx, FString& OutActualOp)
{
	FString Name;
	Patch->TryGetStringField(TEXT("name"), Name);
	UWidget* Existing = FindWidgetInAsset(Asset, Name);

	if (ForgeMindIR::IsDeletePatch(Patch))
	{
		if (Existing == nullptr)
		{
			ReportWidgetOutcome(Ctx, TEXT("widget"), Name, TEXT("WIDGET_NOT_FOUND"),
				FString::Printf(TEXT("widget '%s' is not in the tree, so it cannot be deleted"), *Name));
			OutActualOp = TEXT("failed");
			return false;
		}
		FForgeMindBridgeClient* Client = Bridge();
		TSharedPtr<FJsonObject> Payload = MakePayload(Ctx.Path);
		Payload->SetStringField(TEXT("name"), Name);
		const TSharedPtr<FJsonObject> Result = Client != nullptr ? Client->HandleRemoveWidgetChild(Payload) : nullptr;
		const bool bRemoved = BridgeBool(Result, TEXT("removed"));
		OutActualOp = bRemoved ? TEXT("delete") : TEXT("failed");
		if (!bRemoved)
		{
			ReportWidgetOutcome(Ctx, TEXT("widget"), Name, BridgeCode(Result, TEXT("WIDGET_NOT_FOUND")),
				FString::Printf(TEXT("widget '%s' could not be removed: %s"), *Name, *BridgeReason(Result)));
		}
		return bRemoved;
	}

	FString WantedType;
	Patch->TryGetStringField(TEXT("widgetType"), WantedType);
	if (WantedType.IsEmpty())
	{
		Patch->TryGetStringField(TEXT("type"), WantedType);
	}

	if (Existing == nullptr)
	{
		// Nothing to match by name: this is an add (UMG IR rules section 4.2), placed under
		// the parent the patch names when it names one.
		FString Parent;
		Patch->TryGetStringField(TEXT("parent"), Parent);
		int32 Added = 0;
		const bool bOk = BuildWidgetNode(Ctx.Path, Patch, Parent, Ctx, Added, 1);
		OutActualOp = (bOk && Added > 0) ? TEXT("add") : TEXT("failed");
		return OutActualOp == TEXT("add");
	}

	// widgetType is immutable through a replace (UMG IR rules section 8.3): swapping the
	// class of an attached widget is delete + add, because the engine slot and the promoted
	// variable both follow the original class.
	if (!WantedType.IsEmpty() && Existing->GetClass()->GetName() != WantedType)
	{
		ReportWidgetOutcome(Ctx, TEXT("widget"), Name, TEXT("WIDGET_TYPE_MISMATCH"),
			FString::Printf(TEXT("widget '%s' is %s; a widget patch cannot replace it with %s - delete it and add the new one"),
				*Name, *Existing->GetClass()->GetName(), *WantedType));
		OutActualOp = TEXT("failed");
		return false;
	}

	// Replace: the subtree and the attributes of this node are re-stated, so walk what the
	// patch carries. Children that already exist are updated in place (a replace is a whole-
	// subtree statement, and re-adding an existing name only hits the duplicate-name refusal);
	// children that do not exist yet are added under this widget.
	bool bOk = true;
	const TSharedPtr<FJsonObject>* SlotProps = nullptr;
	if (Patch->TryGetObjectField(TEXT("slot"), SlotProps) && SlotProps != nullptr)
	{
		// One patch for the whole slot. The attributes are a set - a box size is the pair
		// sizeRule + sizeValue - so sending them key by key asked the slot to accept half a size,
		// which it refuses, and the rest of the set arrived as separate refusals.
		TSharedRef<FJsonObject> Whole = MakeShared<FJsonObject>();
		Whole->SetStringField(TEXT("type"), TEXT("slot"));
		Whole->SetStringField(TEXT("name"), Name);
		Whole->SetObjectField(TEXT("properties"), SlotAttributesOf(*SlotProps));
		FString IgnoredOp;
		bOk &= ApplySlotPatch(Asset, Whole, Ctx, IgnoredOp);
	}

	for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Patch->Values)
	{
		if (WidgetStructuralKeys().Contains(Pair.Key) || Pair.Key == TEXT("parent"))
		{
			continue;
		}
		if (Pair.Key == TEXT("headerContent") || Pair.Key == TEXT("bodyContent"))
		{
			// Named-content subtrees ride the build funnel on create (BuildWidgetNode routes
			// them through contentSlot). Replacing one in place would mean tearing down and
			// re-creating the subtree under the host's named slot, which a widget patch does
			// not express - refusing names the gap instead of silently keeping the old tree.
			Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"),
				FString::Printf(TEXT("a replace on '%s' cannot restate %s; named content is authored on create (delete the host and re-add it to change the subtree)"),
					*Name, *Pair.Key));
			bOk = false;
			continue;
		}
		SetWidgetProperty(Ctx.Path, Name, Pair.Key, Pair.Value, Ctx);
	}

	int32 AddedChildren = 0;
	const TArray<TSharedPtr<FJsonValue>>* Slots = nullptr;
	if (Patch->TryGetArrayField(TEXT("slots"), Slots))
	{
		for (const TSharedPtr<FJsonValue>& Entry : *Slots)
		{
			const TSharedPtr<FJsonObject> SlotObject = Entry->AsObject();
			if (!SlotObject.IsValid())
			{
				continue;
			}
			const TSharedPtr<FJsonObject>* ChildPtr = nullptr;
			SlotObject->TryGetObjectField(TEXT("widget"), ChildPtr);
			if (ChildPtr != nullptr && (*ChildPtr).IsValid())
			{
				bOk &= ReplaceOrAddChild(Asset, *ChildPtr, Name, SlotAttributesOf(SlotObject), Ctx, AddedChildren, 2);
			}
		}
	}
	const TSharedPtr<FJsonObject>* ChildObject = nullptr;
	if (Patch->TryGetObjectField(TEXT("child"), ChildObject) && ChildObject != nullptr && (*ChildObject).IsValid())
	{
		bOk &= ReplaceOrAddChild(Asset, *ChildObject, Name, TSharedPtr<FJsonObject>(), Ctx, AddedChildren, 2);
	}

	OutActualOp = bOk ? TEXT("replace") : TEXT("failed");
	return bOk;
}

bool FWidgetIRHandler::ReplaceOrAddChild(UObject* Asset, const TSharedPtr<FJsonObject>& Node,
	const FString& ParentName, const TSharedPtr<FJsonObject>& SlotAttributes,
	FIRApplyContext& Ctx, int32& OutWidgetCount, int32 Depth)
{
	if (!Node.IsValid())
	{
		return false;
	}
	FString ChildName;
	Node->TryGetStringField(TEXT("name"), ChildName);
	if (FindWidgetInAsset(Asset, ChildName) == nullptr)
	{
		// A new name is an add, under the parent the replace names.
		return BuildWidgetNode(Ctx.Path, Node, ParentName, Ctx, OutWidgetCount, Depth, SlotAttributes);
	}

	// The child exists: convert its definition node to the patch shape the same judgment
	// runs on and continue the replace below it. The slot attributes come from the parent's
	// slots[] entry when it states them, otherwise from the node's own "slot" (the read-back
	// shape); either way the patch carries the whole set, which the slot writer requires.
	TSharedRef<FJsonObject> ChildPatch = MakeShared<FJsonObject>();
	ChildPatch->SetStringField(TEXT("type"), TEXT("widget"));
	ChildPatch->SetStringField(TEXT("name"), ChildName);
	FString ChildType;
	Node->TryGetStringField(TEXT("type"), ChildType);
	if (ChildType.IsEmpty())
	{
		Node->TryGetStringField(TEXT("widgetType"), ChildType);
	}
	ChildPatch->SetStringField(TEXT("widgetType"), ChildType);
	TSharedPtr<FJsonObject> EffectiveSlot = SlotAttributes;
	if ((!EffectiveSlot.IsValid() || EffectiveSlot->Values.Num() == 0))
	{
		const TSharedPtr<FJsonObject>* OwnSlot = nullptr;
		if (Node->TryGetObjectField(TEXT("slot"), OwnSlot) && OwnSlot != nullptr)
		{
			EffectiveSlot = *OwnSlot;
		}
	}
	if (EffectiveSlot.IsValid() && EffectiveSlot->Values.Num() > 0)
	{
		ChildPatch->SetObjectField(TEXT("slot"), EffectiveSlot);
	}
	for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Node->Values)
	{
		if (WidgetStructuralKeys().Contains(Pair.Key))
		{
			// Named-content keys stay on the converted patch: they carry subtrees the
			// replace judgment has to see (and refuse there, if a replace reaches them),
			// so dropping them here would lose content silently.
			if (Pair.Key != TEXT("headerContent") && Pair.Key != TEXT("bodyContent"))
			{
				continue;
			}
		}
		ChildPatch->SetField(Pair.Key, Pair.Value);
	}
	FString IgnoredOp;
	return ApplyWidgetPatch(Asset, ChildPatch, Ctx, IgnoredOp);
}

bool FWidgetIRHandler::ApplyPropertyPatch(UObject* Asset, const TSharedPtr<FJsonObject>& Patch, FIRApplyContext& Ctx, FString& OutActualOp)
{
	FString Name, PropertyName;
	Patch->TryGetStringField(TEXT("name"), Name);
	Patch->TryGetStringField(TEXT("property"), PropertyName);

	UWidget* Widget = FindWidgetInAsset(Asset, Name);
	if (Widget == nullptr)
	{
		// The patch names a widget that is not in the tree. Reporting WIDGET_NOT_FOUND here
		// is what makes a stale name visible instead of silently writing nothing.
		ReportWidgetOutcome(Ctx, TEXT("widgetProperty"), Name,
			TEXT("WIDGET_NOT_FOUND"), FString::Printf(TEXT("widget '%s' is not in the widget tree of %s"), *Name, *Ctx.Path));
		OutActualOp = TEXT("failed");
		return false;
	}

	if (ForgeMindIR::IsDeletePatch(Patch))
	{
		if (PropertyName.IsEmpty())
		{
			Ctx.Warn(TEXT("INVALID_VALUE"), TEXT("a delete patch on widgetProperty needs the property key naming which attribute to reset"));
			OutActualOp = TEXT("failed");
			return false;
		}
		FString Reason;
		if (!ResetPropertyToDefault(Widget, PropertyName, Reason))
		{
			ReportWidgetOutcome(Ctx, TEXT("widgetProperty"),
				FString::Printf(TEXT("%s.%s"), *Name, *PropertyName), TEXT("PROPERTY_NOT_FOUND"), Reason);
			OutActualOp = TEXT("failed");
			return false;
		}
		OutActualOp = TEXT("delete");
		return true;
	}

	if (PropertyName.IsEmpty())
	{
		Ctx.Warn(TEXT("INVALID_VALUE"), TEXT("widgetProperty patch without a property key"));
		OutActualOp = TEXT("failed");
		return false;
	}

	// The return value is the conclusion of the write. Counting newly added warnings - what this used
	// to do - stopped meaning anything the moment a refused value stopped raising a warning.
	const bool bOk = SetWidgetProperty(Ctx.Path, Name, PropertyName, Patch->TryGetField(TEXT("value")), Ctx);
	OutActualOp = bOk ? TEXT("replace") : TEXT("failed");
	return bOk;
}

bool FWidgetIRHandler::ApplySlotPatch(UObject* Asset, const TSharedPtr<FJsonObject>& Patch, FIRApplyContext& Ctx, FString& OutActualOp)
{
	FString Name, PropertyName;
	Patch->TryGetStringField(TEXT("name"), Name);
	Patch->TryGetStringField(TEXT("property"), PropertyName);

	UWidget* Widget = FindWidgetInAsset(Asset, Name);
	if (Widget == nullptr)
	{
		ReportWidgetOutcome(Ctx, TEXT("slot"), Name,
			TEXT("WIDGET_NOT_FOUND"), FString::Printf(TEXT("widget '%s' is not in the widget tree of %s"), *Name, *Ctx.Path));
		OutActualOp = TEXT("failed");
		return false;
	}

	if (ForgeMindIR::IsDeletePatch(Patch))
	{
		// Resetting a slot attribute needs the slot class default, and the IR key is not an
		// engine member name - the translation lives in the bridge's slot table, which has no
		// reset path yet. Reported instead of guessed.
		Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"),
			FString::Printf(TEXT("deleting slot attribute '%s' of widget '%s' needs a slot reset path (open gap)"), *PropertyName, *Name));
		OutActualOp = TEXT("failed");
		return false;
	}

	// Deliberately a different command from widgetProperty: the value lives on the panel
	// slot object and the names are the slot vocabulary, so routing it through the widget
	// property writer - as this handler used to - wrote to the widget instead of its slot.
	FForgeMindBridgeClient* Client = Bridge();
	TSharedPtr<FJsonObject> Payload = MakePayload(Ctx.Path);
	Payload->SetStringField(TEXT("widget"), Name);
	const TSharedPtr<FJsonObject>* WholeSlot = nullptr;
	const bool bWholeSlot = Patch->TryGetObjectField(TEXT("properties"), WholeSlot) && WholeSlot != nullptr;
	if (bWholeSlot)
	{
		Payload->SetObjectField(TEXT("properties"), *WholeSlot);
	}
	else
	{
		Payload->SetStringField(TEXT("property"), PropertyName);
		Payload->SetField(TEXT("value"), Patch->TryGetField(TEXT("value")));
	}

	const TSharedPtr<FJsonObject> Result = Client != nullptr ? Client->HandleSetWidgetSlotProperty(Payload) : nullptr;
	const bool bSet = BridgeBool(Result, TEXT("set"));
	if (!bSet)
	{
		ReportWidgetOutcome(Ctx, TEXT("slot"), Name, BridgeCode(Result, TEXT("PANEL_SLOT_MISMATCH")),
			FString::Printf(TEXT("widget '%s' slot %s: %s"), *Name,
				bWholeSlot ? TEXT("attributes") : *FString::Printf(TEXT("attribute '%s'"), *PropertyName),
				*BridgeReason(Result)));
	}
	OutActualOp = bSet ? TEXT("replace") : TEXT("failed");
	return bSet;
}

/**
 * graphNode / graphConnection patches.
 *
 * Both are forwarded to the blueprint commands the widget graph uses, but the domain's
 * patch schema names a target rather than a construction: { graphName, nodeId, properties }
 * and { graphName, from, to }. There is no command that addresses an existing node by id
 * and none that resolves a pin id across graphs, so a patch that does not also carry what
 * the creation commands need is refused with the reason spelled out - the alternative was
 * the generic UNSUPPORTED_PATCH_TYPE that hides which half is missing.
 */
bool FWidgetIRHandler::ApplyGraphPatch(const FString& GraphName, const TSharedPtr<FJsonObject>& Patch,
	const TCHAR* Kind, FIRApplyContext& Ctx)
{
	FForgeMindBridgeClient* Client = Bridge();
	if (Client == nullptr)
	{
		Ctx.Warn(TEXT("UPDATE_FAILED"), TEXT("bridge client is not available"));
		return false;
	}

	FString NodeClass = ForgeMindIR::FirstString(Patch, { TEXT("nodeClass"), TEXT("class") });
	if (FCString::Strcmp(Kind, TEXT("graphNode")) == 0)
	{
		if (NodeClass.IsEmpty())
		{
			Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"),
				FString::Printf(TEXT("graphNode patch in graph '%s' carries no nodeClass; updating an existing node by id has no bridge command yet (open gap)"), *GraphName));
			return false;
		}
		TSharedPtr<FJsonObject> Payload = MakePayload(Ctx.Path);
		Payload->SetStringField(TEXT("graphName"), GraphName);
		Payload->SetStringField(TEXT("class"), NodeClass);
		FString NodeName;
		if (Patch->TryGetStringField(TEXT("name"), NodeName) && !NodeName.IsEmpty())
		{
			Payload->SetStringField(TEXT("name"), NodeName);
		}
		const TSharedPtr<FJsonObject> Result = Client->HandleAddBlueprintNode(Payload);
		if (BridgeBool(Result, TEXT("added")))
		{
			return true;
		}
		Ctx.Warn(TEXT("UPDATE_FAILED"), FString::Printf(TEXT("graphNode '%s' in graph '%s': %s"), *NodeClass, *GraphName, *BridgeReason(Result)));
		return false;
	}

	FString FromNode, FromPin, ToNode, ToPin;
	const TSharedPtr<FJsonObject>* FromObject = nullptr;
	const TSharedPtr<FJsonObject>* ToObject = nullptr;
	if (Patch->TryGetObjectField(TEXT("from"), FromObject) && FromObject != nullptr)
	{
		(*FromObject)->TryGetStringField(TEXT("node"), FromNode);
		(*FromObject)->TryGetStringField(TEXT("pin"), FromPin);
	}
	else
	{
		Patch->TryGetStringField(TEXT("fromNode"), FromNode);
		Patch->TryGetStringField(TEXT("fromPin"), FromPin);
	}
	if (Patch->TryGetObjectField(TEXT("to"), ToObject) && ToObject != nullptr)
	{
		(*ToObject)->TryGetStringField(TEXT("node"), ToNode);
		(*ToObject)->TryGetStringField(TEXT("pin"), ToPin);
	}
	else
	{
		Patch->TryGetStringField(TEXT("toNode"), ToNode);
		Patch->TryGetStringField(TEXT("toPin"), ToPin);
	}
	if (FromNode.IsEmpty() || FromPin.IsEmpty() || ToNode.IsEmpty() || ToPin.IsEmpty())
	{
		Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"),
			FString::Printf(TEXT("graphConnection patch in graph '%s' names pins by id only; the bridge addresses a wire by node and pin name (open gap for id-based pins)"), *GraphName));
		return false;
	}

	TSharedPtr<FJsonObject> Payload = MakePayload(Ctx.Path);
	Payload->SetStringField(TEXT("graphName"), GraphName);
	Payload->SetStringField(TEXT("fromNode"), FromNode);
	Payload->SetStringField(TEXT("fromPin"), FromPin);
	Payload->SetStringField(TEXT("toNode"), ToNode);
	Payload->SetStringField(TEXT("toPin"), ToPin);
	const TSharedPtr<FJsonObject> Result = Client->HandleConnectBlueprintPins(Payload);
	if (BridgeBool(Result, TEXT("connected")))
	{
		return true;
	}
	Ctx.Warn(TEXT("UPDATE_FAILED"), FString::Printf(TEXT("graphConnection in graph '%s': %s"), *GraphName, *BridgeReason(Result)));
	return false;
}

bool FWidgetIRHandler::Update(UObject* Asset, FIRApplyContext& Ctx)
{
	FForgeMindBridgeClient* Client = Bridge();
	if (Client == nullptr)
	{
		Ctx.Fail(TEXT("UPDATE_FAILED"), TEXT("bridge client is not available"));
		return false;
	}

	// widget_animation patches: the duration and rate are real MovieScene state and are
	// written directly; the authoring side (tracks, sections, keyframes) needs the Sequencer
	// binding plumbing this domain has never had, so it is refused by name instead of
	// falling into the generic unsupported branch that gave no clue which half was missing.
	if (Ctx.AssetType == TEXT("widget_animation"))
	{
		UWidgetAnimation* Animation = Cast<UWidgetAnimation>(Asset);
		UMovieScene* Scene = Animation != nullptr ? Animation->GetMovieScene() : nullptr;
		for (const TSharedPtr<FJsonValue>& Entry : Ctx.Patches)
		{
			const TSharedPtr<FJsonObject> Patch = Entry->AsObject();
			if (!Patch.IsValid())
			{
				continue;
			}
			FString Type;
			Patch->TryGetStringField(TEXT("type"), Type);
			FString ActualOp = TEXT("failed");
			bool bOk = false;

			if (Type == TEXT("length") && Scene != nullptr)
			{
				const FFrameRate Rate = AnimationRate(Ctx.Definition.IsValid() ? Ctx.Definition : Patch);
				double Length = 0.0;
			if (ReadJsonNumber(Patch, TEXT("value"), Length) || ReadJsonNumber(Patch, TEXT("length"), Length))
			{
				Scene->SetDisplayRate(Rate);
				const FFrameRate TickRate = Scene->GetTickResolution();
				const double SafeLength = FMath::Max(0.0, Length);
				const FFrameNumber Duration = TickRate.AsFrameNumber(SafeLength);
				Scene->SetPlaybackRange(FFrameNumber(0), Duration.Value);
				Scene->GetEditorData().WorkStart = 0.0;
				Scene->GetEditorData().WorkEnd = SafeLength;
				ActualOp = TEXT("replace");
				bOk = true;
			}
				else
				{
					Ctx.Warn(TEXT("INVALID_VALUE"), TEXT("a length patch on widget_animation needs a numeric value"));
				}
			}
			else if (Type == TEXT("frameRate") && Scene != nullptr)
			{
				Scene->SetDisplayRate(AnimationRate(Patch));
				ActualOp = TEXT("replace");
				bOk = true;
			}
			else if (Type == TEXT("track") || Type == TEXT("section") || Type == TEXT("keyframe"))
			{
				Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"),
					FString::Printf(TEXT("widget_animation '%s' patch: channel authoring over the MovieScene (%s) is not implemented by this handler yet (open gap)"),
						*Type, *Ctx.Path));
			}
			else
			{
				Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"),
					FString::Printf(TEXT("patch type '%s' is not handled for widget_animation"), *Type));
			}
			Ctx.AddPatchResult(ActualOp, Type, FString(), bOk, FString(), bOk ? FString() : TEXT("UNSUPPORTED_PATCH_TYPE"));
		}
		return true;
	}

	for (const TSharedPtr<FJsonValue>& Entry : Ctx.Patches)
	{
		const TSharedPtr<FJsonObject> Patch = Entry->AsObject();
		if (!Patch.IsValid())
		{
			continue;
		}
		FString Type, Name;
		Patch->TryGetStringField(TEXT("type"), Type);
		Patch->TryGetStringField(TEXT("name"), Name);

		FString ActualOp = TEXT("failed");
		bool bOk = false;
		FString ErrorCode;

		if (Type == TEXT("widget"))
		{
			bOk = ApplyWidgetPatch(Asset, Patch, Ctx, ActualOp);
		}
		else if (Type == TEXT("widgetProperty"))
		{
			bOk = ApplyPropertyPatch(Asset, Patch, Ctx, ActualOp);
		}
		else if (Type == TEXT("slot"))
		{
			bOk = ApplySlotPatch(Asset, Patch, Ctx, ActualOp);
		}
		else if (Type == TEXT("animationReference"))
		{
			bOk = ApplyAnimationReferencePatch(Patch, Ctx, ActualOp);
		}
		else if (Type == TEXT("graphNode") || Type == TEXT("graphConnection"))
		{
			FString GraphName;
			Patch->TryGetStringField(TEXT("graphName"), GraphName);
			bOk = ApplyGraphPatch(GraphName, Patch, *Type, Ctx);
			if (bOk)
			{
				ActualOp = TEXT("replace");
			}
		}
		else if (Type == TEXT("binding"))
		{
			// Same helper as definition.bindings; a patch addresses one existing widget binding.
			FString Reason;
			UWidgetBlueprint* Host = Cast<UWidgetBlueprint>(Asset);
			bOk = ForgeMindBlueprintUtils::ApplyWidgetFunctionBinding(Host, Patch, Reason);
			if (!bOk)
			{
				Ctx.Warn(TEXT("BINDING_FAILED"), Reason);
				ErrorCode = TEXT("BINDING_FAILED");
			}
			else
			{
				ActualOp = TEXT("replace");
			}
		}
		else
		{
			Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"),
				FString::Printf(TEXT("patch type '%s' is not handled by the UMG domain"), *Type));
			ErrorCode = TEXT("UNSUPPORTED_PATCH_TYPE");
		}

		// The code needs no local resolution: AddPatchResult fills a failed entry from the code the
		// item emitted (a refusal through LastItemCode, a fault through Warn) and falls back to
		// UPDATE_FAILED - the same fixed state every domain now leaves, enforced in one place.
		Ctx.AddPatchResult(ActualOp, Type, Name, bOk, FString(), ErrorCode);
	}
	return true;
}

bool FWidgetIRHandler::DeleteAsset(FIRApplyContext& Ctx)
{
	// A widget animation is a subobject of its blueprint, so deleting it means detaching it from
	// the owner's Animations array. Falling through to the package delete below would either fail
	// or remove the blueprint that holds it.
	if (UWidgetAnimation* Animation = Cast<UWidgetAnimation>(ForgeMindIR::ResolveObjectPath(Ctx.Path)))
	{
#if WITH_EDITORONLY_DATA
		UWidgetBlueprint* Host = Cast<UWidgetBlueprint>(Animation->GetOuter());
		if (Host != nullptr)
		{
			Host->Animations.Remove(Animation);
			Host->MarkPackageDirty();
			FBlueprintEditorUtils::MarkBlueprintAsStructurallyModified(Host);
			Animation->MarkAsGarbage();
			return true;
		}
#endif
		Ctx.Fail(TEXT("HOST_NOT_FOUND"),
			FString::Printf(TEXT("widget animation '%s' is not owned by a widget blueprint, so it cannot be detached"),
				*Animation->GetName()));
		return false;
	}

	FString Error;
	if (!ForgeMindIR::DeleteAssetObject(Ctx.Path, Error))
	{
		Ctx.Fail(TEXT("DELETE_FAILED"), Error);
		return false;
	}
	return true;
}

bool FWidgetIRHandler::CompileAsset(UObject* Asset, FIRApplyContext& Ctx)
{
	FForgeMindBridgeClient* Client = Bridge();
	if (Client == nullptr || Cast<UBlueprint>(Asset) == nullptr)
	{
		return IIRHandler::CompileAsset(Asset, Ctx);
	}
	const bool bCompiled = BridgeBool(Client->HandleCompileBlueprint(MakePayload(Ctx.Path)), TEXT("compiled"));
	if (!bCompiled)
	{
		Ctx.Warn(TEXT("WIDGET_COMPILATION_FAILED"), TEXT("widget blueprint reported compile errors"));
	}
	return bCompiled;
}

/**
 * Serializes the asset back into the definition shape the create path accepts.
 *
 * This is the half the domain hinges on: the previous version emitted one flat
 * {type, name} entry per widget, so an IR read from the editor could not be fed back into
 * update at all (UMG IR rules section 7), and a baseline taken from it could only ever
 * freeze widget names. The tree is now walked from the root, carrying the properties and
 * slot attributes the writer reads.
 */
TSharedPtr<FJsonObject> FWidgetIRHandler::Read(UObject* Asset, FIRApplyContext& Ctx)
{
	TSharedRef<FJsonObject> Definition = MakeShared<FJsonObject>();

	if (UWidgetBlueprint* WidgetBP = Cast<UWidgetBlueprint>(Asset))
	{
		if (WidgetBP->ParentClass != nullptr)
		{
			Definition->SetStringField(TEXT("extends"), WidgetBP->ParentClass->GetName());
		}

		UWidget* Root = WidgetBP->WidgetTree != nullptr ? WidgetBP->WidgetTree->RootWidget.Get() : nullptr;
		TArray<TSharedPtr<FJsonValue>> Tree;
		if (Root != nullptr)
		{
			if (const TSharedPtr<FJsonObject> RootNode = ReadWidgetNode(Root))
			{
				Tree.Add(MakeShared<FJsonValueObject>(RootNode));
			}
		}
		Definition->SetArrayField(TEXT("widgetTree"), Tree);

		UBlueprint* Blueprint = Cast<UBlueprint>(WidgetBP);
		TArray<TSharedPtr<FJsonValue>> Graphs;
		if (Blueprint != nullptr)
		{
			auto AddGraph = [&Graphs](UEdGraph* Graph, const TCHAR* Kind)
			{
				if (Graph == nullptr)
				{
					return;
				}
				TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
				Entry->SetStringField(TEXT("name"), Graph->GetFName().ToString());
				Entry->SetStringField(TEXT("kind"), Kind);
				Entry->SetNumberField(TEXT("nodeCount"), Graph->Nodes.Num());
				TArray<TSharedPtr<FJsonValue>> Nodes;
				TArray<TSharedPtr<FJsonValue>> Connections;
				for (UEdGraphNode* Node : Graph->Nodes)
				{
					if (Node == nullptr)
					{
						continue;
					}
					TSharedRef<FJsonObject> NodeJson = MakeShared<FJsonObject>();
					NodeJson->SetStringField(TEXT("nodeClass"), Node->GetClass()->GetName());
					// 5.0's UEdGraphNode exposes the identifier as the public NodeGuid member; the
					// GetNodeGUID() accessor belongs to later engine versions (same idiom as
					// ForgeMindBlueprintUtils' node listing).
					NodeJson->SetStringField(TEXT("nodeId"), Node->NodeGuid.ToString());
					Nodes.Add(MakeShared<FJsonValueObject>(NodeJson));

					// The wires leave the graph too - the same rule the blueprint domain's GraphToIR
					// applies (ForgeMindIR_Blueprint.cpp:251-274). Without them the read-back described a
					// pile of unconnected nodes: the designer would show the event and its setter with
					// nothing between them, and a read IR could not be fed back into create without losing
					// every connection (UMG IR rules section 7). Output spelling stays the read-side one
					// (fromNode/fromPin/toNode/toPin); ConnectGraph accepts that spelling alongside the
					// write-side source*/target* names precisely so this round trip holds.
					for (const UEdGraphPin* Pin : Node->Pins)
					{
						if (Pin == nullptr || Pin->bHidden || Pin->Direction != EGPD_Output)
						{
							continue;
						}
						for (const UEdGraphPin* Linked : Pin->LinkedTo)
						{
							const UEdGraphNode* OtherNode = Linked != nullptr ? Linked->GetOwningNodeUnchecked() : nullptr;
							if (OtherNode == nullptr)
							{
								continue;
							}
							TSharedRef<FJsonObject> Wire = MakeShared<FJsonObject>();
							Wire->SetStringField(TEXT("fromNode"), Node->NodeGuid.ToString());
							Wire->SetStringField(TEXT("fromPin"), Pin->PinName.ToString());
							Wire->SetStringField(TEXT("toNode"), OtherNode->NodeGuid.ToString());
							Wire->SetStringField(TEXT("toPin"), Linked->PinName.ToString());
							Connections.Add(MakeShared<FJsonValueObject>(Wire));
						}
					}
				}
				Entry->SetArrayField(TEXT("nodes"), Nodes);
				Entry->SetArrayField(TEXT("connections"), Connections);
				// A function graph reports its return parameters too, read off the shell's result node.
				// The write side sends outputs to create_function_graph; without this half the read IR could
				// not round-trip a function, and "the function exists but has no return value" was invisible
				// to every test (Umg_Gen2_B, owner report 2026-11-22). The result node's non-exec input pins
				// are exactly the declared return parameters, each carrying the default the body assigns.
				// A result pin's own default is NOT that value: user-defined pins restore from one
				// FString on reload, so the same asset read 'Header' before reload and '' after while
				// the constant actually lived on the MakeLiteralText wire all along (owner finding
				// "baseline unstable is a bug", 2026-11-22, run 20261122_2002). Resolve the value of
				// the wire source so the IR reports what the function returns in every state.
				auto StablePinValue = [](const UEdGraphPin* P) -> FString
				{
					if (P == nullptr)
					{
						return FString();
					}
					return P->PinType.PinCategory == FName(TEXT("text"))
						? P->DefaultTextValue.ToString() : P->DefaultValue;
				};
				if (FString(Kind).Equals(TEXT("function"), ESearchCase::IgnoreCase))
				{
					TArray<TSharedPtr<FJsonValue>> Outputs;
					for (const UEdGraphNode* Node : Graph->Nodes)
					{
						if (Node == nullptr || Node->GetClass()->GetName() != TEXT("K2Node_FunctionResult"))
						{
							continue;
						}
						for (const UEdGraphPin* Pin : Node->Pins)
						{
							if (Pin == nullptr || Pin->Direction != EGPD_Input
								|| Pin->PinType.PinCategory == FName(TEXT("exec")))
							{
								continue;
							}
							TSharedRef<FJsonObject> Out = MakeShared<FJsonObject>();
							Out->SetStringField(TEXT("name"), Pin->PinName.ToString());
							Out->SetStringField(TEXT("type"), Pin->PinType.PinCategory.ToString());
							// When the result pin is wired, the wire source is the returned constant:
							// the pin's own default is ignored by the compiler and is not stable across
							// reload. A MakeLiteralText source keeps its FText on the call node's input
							// pin; walk to a pin that actually carries a value so both channels and both
							// states report the same literal. Unwired pins keep the historical behaviour.
							FString Resolved = StablePinValue(Pin);
							if (Pin->LinkedTo.Num() > 0)
							{
								for (const UEdGraphPin* SourcePin : Pin->LinkedTo)
								{
									if (SourcePin == nullptr)
									{
										continue;
									}
									const UEdGraphNode* SourceNode = SourcePin->GetOwningNode();
									if (SourceNode == nullptr)
									{
										continue;
									}
									for (const UEdGraphPin* Candidate : SourceNode->Pins)
									{
										const FString CandidateValue = StablePinValue(Candidate);
										if (!CandidateValue.IsEmpty())
										{
											Resolved = CandidateValue;
											break;
										}
									}
									if (!Resolved.IsEmpty())
									{
										break;
									}
								}
							}
							Out->SetStringField(TEXT("defaultValue"), Resolved);
							Outputs.Add(MakeShared<FJsonValueObject>(Out));
						}
					}
					Entry->SetArrayField(TEXT("outputs"), Outputs);
				}
				Graphs.Add(MakeShared<FJsonValueObject>(Entry));
			};
			for (UEdGraph* Graph : Blueprint->FunctionGraphs)
			{
				AddGraph(Graph, TEXT("function"));
			}
			for (UEdGraph* Graph : Blueprint->UbergraphPages)
			{
				AddGraph(Graph, TEXT("event"));
			}
		}
		Definition->SetArrayField(TEXT("graphs"), Graphs);

#if WITH_EDITORONLY_DATA
		TArray<TSharedPtr<FJsonValue>> Refs;
		for (UWidgetAnimation* Animation : WidgetBP->Animations)
		{
			if (Animation == nullptr)
			{
				continue;
			}
			TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
			Entry->SetStringField(TEXT("name"), Animation->GetName());
			Entry->SetStringField(TEXT("path"), Animation->GetPathName());
			Refs.Add(MakeShared<FJsonValueObject>(Entry));
		}
		Definition->SetArrayField(TEXT("animationReferences"), Refs);

		TArray<TSharedPtr<FJsonValue>> Bindings;
		for (const FDelegateEditorBinding& Binding : WidgetBP->Bindings)
		{
			TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
			// IR rules 2.1/3.1: propertyName is "Object.Property"; report the object separately too
			// and expose the bound function so a read-modify-write can restate the same binding.
			Entry->SetStringField(TEXT("objectName"), Binding.ObjectName);
			Entry->SetStringField(TEXT("propertyName"), Binding.PropertyName.ToString());
			Entry->SetStringField(TEXT("functionName"), Binding.FunctionName.ToString());
			Entry->SetStringField(TEXT("bindingType"),
				Binding.Kind == EBindingKind::Function ? TEXT("Function") : TEXT("Property"));
			Bindings.Add(MakeShared<FJsonValueObject>(Entry));
		}
		if (Bindings.Num() > 0)
		{
			Definition->SetArrayField(TEXT("bindings"), Bindings);
		}
#endif
		return Definition;
	}

	if (UWidgetAnimation* Animation = Cast<UWidgetAnimation>(Asset))
	{
		UMovieScene* Scene = Animation->GetMovieScene();
		if (Scene != nullptr)
		{
			const FFrameRate Rate = Scene->GetDisplayRate();
			const FFrameRate TickRate = Scene->GetTickResolution();
			const TRange<FFrameNumber> Range = Scene->GetPlaybackRange();
			// TRange in 5.0 offers neither IsInfinite() nor a usable Size() for FFrameNumber (its
			// Size() is a template on the range's DifferenceType, which frame numbers do not provide),
			// so the length comes from the bounds: exclusive upper minus lower is the frame count, and a
			// range that is open at either end has no readable length.
			double Length = 0.0;
			if (Range.HasLowerBound() && Range.HasUpperBound())
			{
				const int32 Frames = (Range.GetUpperBoundValue() - Range.GetLowerBoundValue()).Value;
				Length = static_cast<double>(Frames) * TickRate.Denominator / TickRate.Numerator;
			}
			Definition->SetNumberField(TEXT("length"), Length);
			TSharedRef<FJsonObject> RateJson = MakeShared<FJsonObject>();
			RateJson->SetNumberField(TEXT("numerator"), Rate.Numerator);
			RateJson->SetNumberField(TEXT("denominator"), Rate.Denominator);
			Definition->SetObjectField(TEXT("frameRate"), RateJson);
		}
		else
		{
			Ctx.Warn(TEXT("MOVIESCENE_COMPILE_FAILED"), TEXT("widget animation carries no MovieScene to read"));
		}
		return Definition;
	}

	return Definition;
}

TSharedRef<IIRHandler> MakeWidgetIRHandler()
{
	return MakeShared<FWidgetIRHandler>();
}
