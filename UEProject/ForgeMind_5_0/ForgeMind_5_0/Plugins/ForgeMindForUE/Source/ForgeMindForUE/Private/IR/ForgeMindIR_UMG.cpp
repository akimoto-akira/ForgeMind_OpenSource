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

#include "Blueprint/UserWidget.h"
#include "Blueprint/WidgetTree.h"
#include "Components/ContentWidget.h"
#include "Components/PanelSlot.h"
#include "Components/PanelWidget.h"
#include "Components/Widget.h"
#include "Dom/JsonValue.h"
#include "Engine/Blueprint.h"
#include "Kismet2/BlueprintEditorUtils.h"
#include "MovieScene.h"
#include "UObject/UnrealType.h"
#include "WidgetBlueprint.h"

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

	void ApplyPropertiesTo(UObject* Target, const TSharedPtr<FJsonObject>& Values, const TSet<FString>& Skip, TArray<FIRWarning>& Warnings)
	{
		if (Target == nullptr || !Values.IsValid())
		{
			return;
		}
		for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Values->Values)
		{
			if (Skip.Contains(Pair.Key))
			{
				continue;
			}
			FString Error;
			if (!ForgeMindIR::SetProperty(Target, Pair.Key, Pair.Value, Error))
			{
				Warnings.Add({ TEXT("PROPERTY_NOT_FOUND"), Error });
			}
		}
	}

	/** UMG IR rules section 8.8: the tree depth the domain accepts before refusing. */
	constexpr int32 MaxWidgetTreeDepth = 32;

	/**
	 * Keys that describe where a node sits in the tree rather than what the widget
	 * carries; they are consumed structurally and must never reach the property writer.
	 */
	const TSet<FString>& WidgetStructuralKeys()
	{
		static const TSet<FString> Keys = { TEXT("type"), TEXT("name"), TEXT("slots"), TEXT("child"), TEXT("widgetType"), TEXT("assetPath") };
		return Keys;
	}

	/**
	 * Writes one widget property through set_component_property and, unlike the previous
	 * version of this path, inspects the answer. The command used to be called with its
	 * result dropped on the floor while struct and object values were skipped outright, so
	 * a property that did not exist - or a value the property could not take - produced no
	 * diagnostic at all, and the IR still looked applied.
	 */
	void SetWidgetProperty(const FString& AssetPath, const FString& WidgetName, const FString& PropertyName,
		const TSharedPtr<FJsonValue>& Value, TArray<FIRWarning>& Warnings)
	{
		FForgeMindBridgeClient* Client = Bridge();
		if (Client == nullptr)
		{
			Warnings.Add({ TEXT("WIDGET_COMPILATION_FAILED"), TEXT("bridge client is not available") });
			return;
		}

		TSharedPtr<FJsonObject> Payload = MakePayload(AssetPath);
		Payload->SetStringField(TEXT("component"), WidgetName);
		Payload->SetStringField(TEXT("property"), PropertyName);
		Payload->SetField(TEXT("value"), Value);

		const TSharedPtr<FJsonObject> Result = Client->HandleSetComponentProperty(Payload);
		if (BridgeBool(Result, TEXT("set")))
		{
			return;
		}
		Warnings.Add({ BridgeCode(Result, TEXT("PROPERTY_NOT_FOUND")),
			FString::Printf(TEXT("widget '%s' property '%s': %s"), *WidgetName, *PropertyName, *BridgeReason(Result)) });
	}

	/** Forwards the slot object of a node to add_widget_child, surfacing its refusals. */
	void AttachSlotRequests(const TSharedPtr<FJsonObject>& Node, TSharedPtr<FJsonObject>& Payload, TArray<FIRWarning>& Warnings)
	{
		const TSharedPtr<FJsonObject>* Slot = nullptr;
		if (!Node.IsValid() || !Node->TryGetObjectField(TEXT("slot"), Slot) || Slot == nullptr)
		{
			return;
		}
		Payload->SetObjectField(TEXT("slot"), *Slot);
	}

	void ReportSlotFailures(const TSharedPtr<FJsonObject>& Result, const FString& WidgetName, TArray<FIRWarning>& Warnings)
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
				Warnings.Add({ Text.Left(Split).TrimStart(), Text.Right(Text.Len() - Split - 1).TrimStart() });
			}
			else
			{
				Warnings.Add({ TEXT("PANEL_SLOT_MISMATCH"), FString::Printf(TEXT("widget '%s' slot: %s"), *WidgetName, *Text) });
			}
		}
	}

	/** Recursively materializes one widgetTree node. */
	bool BuildWidgetNode(const FString& AssetPath, const TSharedPtr<FJsonObject>& Node, const FString& ParentName,
		TArray<FIRWarning>& Warnings, int32& OutWidgetCount, int32 Depth)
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
			Warnings.Add({ TEXT("WIDGET_TREE_DEPTH_EXCEEDED"),
				FString::Printf(TEXT("widget tree depth %d exceeds the supported limit %d"), Depth, MaxWidgetTreeDepth) });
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
			Warnings.Add({ TEXT("INVALID_VALUE"), TEXT("widget tree node missing type or name") });
			return false;
		}

		FForgeMindBridgeClient* Client = Bridge();
		if (Client == nullptr)
		{
			Warnings.Add({ TEXT("WIDGET_COMPILATION_FAILED"), TEXT("bridge client is not available") });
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
			Warnings.Add({ TEXT("WIDGET_TREE_CYCLE"),
				FString::Printf(TEXT("widget '%s' references the widget blueprint it lives in (%s)"), *Name, *AssetReference) });
			return false;
		}

		TSharedPtr<FJsonObject> Payload = MakePayload(AssetPath);
		Payload->SetStringField(TEXT("class"), ClassName);
		Payload->SetStringField(TEXT("name"), Name);
		if (!ParentName.IsEmpty())
		{
			Payload->SetStringField(TEXT("parent"), ParentName);
		}
		Payload->SetBoolField(TEXT("promote"), true);
		AttachSlotRequests(Node, Payload, Warnings);

		const TSharedPtr<FJsonObject> Result = Client->HandleAddWidgetChild(Payload);
		if (!BridgeBool(Result, TEXT("added")))
		{
			Warnings.Add({ BridgeCode(Result, TEXT("PANEL_SLOT_MISMATCH")),
				FString::Printf(TEXT("widget '%s' (type=%s) was not added: %s"), *Name, *ClassName, *BridgeReason(Result)) });
			return false;
		}
		++OutWidgetCount;
		ReportSlotFailures(Result, Name, Warnings);

		// Per-widget properties. Object and array values are no longer skipped: a struct
		// property (renderTransform, a brush, a font info) is written through the same
		// converter the Details panel uses, and every refusal comes back as a warning with
		// the command's own code.
		for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Node->Values)
		{
			if (WidgetStructuralKeys().Contains(Pair.Key))
			{
				continue;
			}
			SetWidgetProperty(AssetPath, Name, Pair.Key, Pair.Value, Warnings);
		}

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
					// An empty slot is a deliberate placeholder (UMG IR rules section 8.9),
					// not a failure: nothing to attach, nothing to complain about.
					continue;
				}
				bAllChildrenOk &= BuildWidgetNode(AssetPath, Child, Name, Warnings, OutWidgetCount, Depth + 1);
			}
		}

		// Single-content widgets ("child": {...}).
		const TSharedPtr<FJsonObject>* ChildPtr = nullptr;
		Node->TryGetObjectField(TEXT("child"), ChildPtr);
		if (ChildPtr != nullptr && (*ChildPtr).IsValid())
		{
			bAllChildrenOk &= BuildWidgetNode(AssetPath, *ChildPtr, Name, Warnings, OutWidgetCount, Depth + 1);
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

	TSharedPtr<FJsonObject> WidgetPropertiesToJson(UWidget* Widget)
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
			// Reuse the domain's own reader so a value the writer can set is a value the
			// reader can produce, with no second serialization dialect to keep in sync.
			const TSharedPtr<FJsonValue> Value = ForgeMindIR::GetProperty(Widget, Name);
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
		Node->SetStringField(TEXT("type"), Widget->GetClass()->GetName());
		// The engine prefix-free class name is what the IR vocabulary uses ("TextBlock"),
		// so the value stays directly feedable back into update.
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
			for (UPanelSlot* Slot : Panel->Slots)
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
				if (ReadJsonNumber(**Rate, TEXT("numerator"), Value))
				{
					Numerator = static_cast<int32>(Value);
				}
				if (ReadJsonNumber(**Rate, TEXT("denominator"), Value))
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
		const TSharedPtr<FJsonValue>* Value = Object->TryGetField(Key);
		if (Value == nullptr || !(*Value).IsValid() || (*Value)->Type != EJson::Number)
		{
			return false;
		}
		Out = (*Value)->AsNumber();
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
			Ctx.Warn(TEXT("INVALID_VALUE"), FString::Printf(TEXT("negative animation length %f clamped to 0"), Length));
			Length = 0.0;
		}
		const FFrameNumber Duration = Rate.AsFrameNumber<float>(Length);
		Scene->SetPlaybackRange(TRange<FFrameNumber>(FFrameNumber(0), Duration));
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
			Ctx.Warn(TEXT("WIDGET_ALREADY_EXISTS"),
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
			BuildWidgetNode(Ctx.Path, Value->AsObject(), FString(), Ctx.Warnings, WidgetCount, 1);
		}
	}

	ApplyGraphs(Ctx);

	// Animations authored from inside this blueprint (the UMG DSL's [WidgetAnimation] members that
	// carry length / frameRate) are created in the blueprint itself: a widget animation is UMG data
	// and has no package of its own. The same funnel answers assetType=widget_animation, so the two
	// doors cannot drift.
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
				Ctx.Warn(TEXT("ANIMATION_REFERENCE_NOT_FOUND"),
					FString::Printf(TEXT("widget animation reference '%s' could not be attached"), *Name));
			}
		}
	}

	Ctx.Extra->SetNumberField(TEXT("widgetCount"), WidgetCount);
	Ctx.Extra->SetNumberField(TEXT("animationCount"), AnimationCount);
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
		Name = TEXT("NewAnimation");
		Ctx.Warn(TEXT("INVALID_VALUE"), TEXT("no animation name given; the designer's base name 'NewAnimation' was used"));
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
 * Creates the function graphs the definition names.
 *
 * The domain asks for more than names - the event-binding questions want the nodes and
 * wires inside the graph too - but the DSL never defines a mapping from a statement to a
 * K2 node, so the IR carries graphs[].nodes empty. Creating the graph is the part that
 * can be done truthfully; the body is reported as the open gap it is rather than skipped
 * in silence, which is what let this domain look applied for so long.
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

		if (BridgeBool(Client->HandleCreateFunctionGraph(Payload), TEXT("created")))
		{
			++GraphCount;
		}
		else
		{
			Ctx.Warn(TEXT("GRAPH_CREATE_FAILED"), FString::Printf(TEXT("function graph '%s' could not be created"), *Name));
		}

		const TArray<TSharedPtr<FJsonValue>>* Nodes = nullptr;
		if (Graph->TryGetArrayField(TEXT("nodes"), Nodes) && Nodes->Num() > 0)
		{
			Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"),
				FString::Printf(TEXT("graph '%s' carries %d node entries, but no statement-to-node mapping is defined for this domain yet (open gap)"),
					*Name, Nodes->Num()));
		}
	}
	Ctx.Extra->SetNumberField(TEXT("graphCount"), GraphCount);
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
		Ctx.Warn(TEXT("ANIMATION_REFERENCE_NOT_FOUND"),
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
			Ctx.Warn(TEXT("WIDGET_NOT_FOUND"), FString::Printf(TEXT("animation reference '%s' is not present on %s"), *Name, *Ctx.Path));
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
			Ctx.Warn(TEXT("WIDGET_NOT_FOUND"), FString::Printf(TEXT("widget '%s' is not in the tree, so it cannot be deleted"), *Name));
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
			Ctx.Warn(BridgeCode(Result, TEXT("WIDGET_NOT_FOUND")),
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
		const bool bOk = BuildWidgetNode(Ctx.Path, Patch, Parent, Ctx.Warnings, Added, 1);
		OutActualOp = (bOk && Added > 0) ? TEXT("add") : TEXT("failed");
		return OutActualOp == TEXT("add");
	}

	// widgetType is immutable through a replace (UMG IR rules section 8.3): swapping the
	// class of an attached widget is delete + add, because the engine slot and the promoted
	// variable both follow the original class.
	if (!WantedType.IsEmpty() && Existing->GetClass()->GetName() != WantedType)
	{
		Ctx.Warn(TEXT("WIDGET_TYPE_MISMATCH"),
			FString::Printf(TEXT("widget '%s' is %s; a widget patch cannot replace it with %s - delete it and add the new one"),
				*Name, *Existing->GetClass()->GetName(), *WantedType));
		OutActualOp = TEXT("failed");
		return false;
	}

	// Replace: the subtree and the attributes of this node are re-stated, so walk what the
	// patch carries. Children that do not exist yet are added under this widget.
	bool bOk = true;
	const TSharedPtr<FJsonObject>* SlotProps = nullptr;
	if (Patch->TryGetObjectField(TEXT("slot"), SlotProps) && SlotProps != nullptr)
	{
		for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : (*SlotProps)->Values)
		{
			if (Pair.Key == TEXT("widget"))
			{
				continue;
			}
			TSharedRef<FJsonObject> Single = MakeShared<FJsonObject>();
			Single->SetStringField(TEXT("type"), TEXT("slot"));
			Single->SetStringField(TEXT("name"), Name);
			Single->SetStringField(TEXT("property"), Pair.Key);
			Single->SetField(TEXT("value"), Pair.Value);
			FString IgnoredOp;
			bOk &= ApplySlotPatch(Asset, Single, Ctx, IgnoredOp);
		}
	}

	for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Patch->Values)
	{
		if (WidgetStructuralKeys().Contains(Pair.Key) || Pair.Key == TEXT("parent"))
		{
			continue;
		}
		SetWidgetProperty(Ctx.Path, Name, Pair.Key, Pair.Value, Ctx.Warnings);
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
				bOk &= BuildWidgetNode(Ctx.Path, *ChildPtr, Name, Ctx.Warnings, AddedChildren, 2);
			}
		}
	}
	const TSharedPtr<FJsonObject>* ChildObject = nullptr;
	if (Patch->TryGetObjectField(TEXT("child"), ChildObject) && ChildObject != nullptr && (*ChildObject).IsValid())
	{
		bOk &= BuildWidgetNode(Ctx.Path, *ChildObject, Name, Ctx.Warnings, AddedChildren, 2);
	}

	OutActualOp = bOk ? TEXT("replace") : TEXT("failed");
	return bOk;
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
		Ctx.Warn(TEXT("WIDGET_NOT_FOUND"), FString::Printf(TEXT("widget '%s' is not in the widget tree of %s"), *Name, *Ctx.Path));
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
			Ctx.Warn(TEXT("PROPERTY_NOT_FOUND"), Reason);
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

	const int32 Before = Ctx.Warnings.Num();
	SetWidgetProperty(Ctx.Path, Name, PropertyName, Patch->TryGetField(TEXT("value")), Ctx.Warnings);
	const bool bOk = Ctx.Warnings.Num() == Before;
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
		Ctx.Warn(TEXT("WIDGET_NOT_FOUND"), FString::Printf(TEXT("widget '%s' is not in the widget tree of %s"), *Name, *Ctx.Path));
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
	Payload->SetStringField(TEXT("property"), PropertyName);
	Payload->SetField(TEXT("value"), Patch->TryGetField(TEXT("value")));

	const TSharedPtr<FJsonObject> Result = Client != nullptr ? Client->HandleSetWidgetSlotProperty(Payload) : nullptr;
	const bool bSet = BridgeBool(Result, TEXT("set"));
	if (!bSet)
	{
		Ctx.Warn(BridgeCode(Result, TEXT("PANEL_SLOT_MISMATCH")),
			FString::Printf(TEXT("widget '%s' slot attribute '%s': %s"), *Name, *PropertyName, *BridgeReason(Result)));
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
					const FFrameNumber Duration = Rate.AsFrameNumber<float>(FMath::Max(0.0, Length));
					Scene->SetPlaybackRange(FFrameNumber(0), Duration.Value);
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
			// UWidgetBlueprint::Bindings holds FDelegateEditorBinding entries whose fields this
			// handler has never mapped, so the request is named rather than guessed at.
			Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"),
				FString::Printf(TEXT("binding patch (property '%s'): the widget blueprint binding record is not written by this handler yet (open gap)"),
					*ForgeMindIR::FirstString(Patch, { TEXT("propertyName"), TEXT("property") })));
			ErrorCode = TEXT("UNSUPPORTED_PATCH_TYPE");
		}
		else
		{
			Ctx.Warn(TEXT("UNSUPPORTED_PATCH_TYPE"),
				FString::Printf(TEXT("patch type '%s' is not handled by the UMG domain"), *Type));
			ErrorCode = TEXT("UNSUPPORTED_PATCH_TYPE");
		}

		if (!bOk && ErrorCode.IsEmpty())
		{
			// The most specific code already emitted for this patch is the one the caller
			// needs alongside the result entry; take the newest warning rather than a default.
			ErrorCode = Ctx.Warnings.Num() > 0 ? Ctx.Warnings.Last().Code : TEXT("UPDATE_FAILED");
		}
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
				for (UEdGraphNode* Node : Graph->Nodes)
				{
					if (Node == nullptr)
					{
						continue;
					}
					TSharedRef<FJsonObject> NodeJson = MakeShared<FJsonObject>();
					NodeJson->SetStringField(TEXT("nodeClass"), Node->GetClass()->GetName());
					NodeJson->SetStringField(TEXT("nodeId"), Node->GetNodeGUID().ToString(EGuidFormats::Digits));
					Nodes.Add(MakeShared<FJsonValueObject>(NodeJson));
				}
				Entry->SetArrayField(TEXT("nodes"), Nodes);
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
			Entry->SetStringField(TEXT("propertyName"), Binding.PropertyName.ToString());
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
			const TRange<FFrameNumber> Range = Scene->GetPlaybackRange();
			const double Length = Range.IsEmpty() || Range.IsInfinite()
				? 0.0
				: static_cast<double>(Range.Size().Value) * Rate.Denominator / Rate.Numerator;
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
