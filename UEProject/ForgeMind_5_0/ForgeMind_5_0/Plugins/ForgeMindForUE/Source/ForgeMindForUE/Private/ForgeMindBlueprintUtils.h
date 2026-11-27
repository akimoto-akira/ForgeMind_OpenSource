// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

#pragma once

#include "CoreMinimal.h"
#include "Dom/JsonValue.h"
#include "EdGraph/EdGraphPin.h"
#include "UObject/CoreNetTypes.h"

class UBlueprint;
class UEdGraph;
class UEdGraphNode;
class FProperty;
class UClass;
class UEnum;
class FJsonObject;
class UUserDefinedStruct;
class UWidgetBlueprint;
class UDataTable;
class UPackage;
class UScriptStruct;
class UObject;
class UPanelSlot;
struct FBPVariableDescription;

/**
 * Helpers shared by the blueprint-variable bridge commands
 * (add/set_default/update/list/remove_blueprint_variable). The text
 * vocabularies produced and consumed here are mutually compatible:
 * type text round-trips through add_blueprint_variable, replication
 * condition text through update_blueprint_variable and default value
 * text through set_blueprint_variable_default.
 */
namespace ForgeMindBlueprintUtils
{
	/**
	 * Verifies a compiled variable's default really landed in the CDO and
	 * writes it there when the compiler left the property untouched
	 * (the same write path the Details panel uses for existing variables).
	 */
	bool EnsureCompiledVariableDefault(UBlueprint* Blueprint, const FString& VarName, const FString& ExpectedDefault, FString& OutReason);

	/**
	 * Translates a blueprint-facing enum default into the engine-internal
	 * entry name that pin/property default validation accepts. Accepted
	 * authored forms: display/authored name ("Red"), numeric enum value
	 * ("0"), or the internal entry name ("NewEnumerator0") itself. Returns
	 * false with OutReason listing the valid entries when unknown.
	 *
	 * Bitmask combination defaults ("A|C" / "EMyFlags.A | EMyFlags.C") are
	 * also accepted: the tokens are split on "|", the optional "EnumName."
	 * prefix is stripped from each segment, every entry is resolved and the
	 * values are OR-ed into *OutCombinedValue. A combination has no single
	 * entry name and the engine's text chain never parses one, so
	 * OutInternalName comes back empty for combinations and the caller is
	 * expected to write the byte straight into the property (the editor's
	 * bitmask checkbox is the same OR-per-flag write). Callers that can only
	 * take a text default (set_pin_default_value) pass null for
	 * OutCombinedValue and treat an empty OutInternalName as unsupported.
	 */
	bool TranslateEnumDefaultText(const UEnum* Enum, const FString& AuthoredDefault, FString& OutInternalName, FString& OutReason, int64* OutCombinedValue = nullptr);

	/**
	 * Where a variable name lives on a blueprint's class. This is the single
	 * answer both the add path and the IR op inference need, because
	 * FBlueprintEditorUtils::AddMemberVariable rejects every name that is
	 * already visible anywhere in the class chain
	 * (FBlueprintEditorUtils::GetClassVariableList walks the parent
	 * blueprints, their SCS variables, their timelines and the native
	 * properties) - a child blueprint can never redeclare a parent's variable,
	 * it can only override its default.
	 */
	struct FBlueprintVariableLookup
	{
		/** This blueprint's own declaration, when it has one. */
		FBPVariableDescription* LocalDesc = nullptr;
		/** The compiled property (local or inherited); null while nothing is compiled. */
		FProperty* Property = nullptr;
		/** Class that declares Property - the generated class or the owning ancestor. */
		UClass* OwnerClass = nullptr;
		/** The name is taken, but not by this blueprint - an ancestor's variable or a native property. */
		bool bInherited = false;
		/** The name is taken anywhere in the class chain (also SCS component variables and timelines). */
		bool bNameTaken = false;
	};

	FBlueprintVariableLookup LookupBlueprintVariable(UBlueprint* Blueprint, const FString& VarName);

	/**
	 * The one write path for "give this class property a default": writes into
	 * the generated class CDO, which is the object the Class Defaults tab
	 * edits - so the same call serves a variable this blueprint declares and
	 * one it only inherits (a child overrides a parent's default exactly this
	 * way, and the compiler carries the value over to the next CDO through
	 * CopyPropertiesForUnrelatedObjects). The JSON default is normalized
	 * through the pin type derived from the property, so scalars, structs,
	 * containers and object references all take the same text form the
	 * compiler itself would produce.
	 */
	bool WritePropertyDefaultToClassCDO(UBlueprint* Blueprint, const FBlueprintVariableLookup& Lookup,
		const TSharedPtr<FJsonValue>& DefaultJson, FString& OutAppliedText, FString& OutReason,
		TArray<FString>& OutWarnings);

	/**
	 * Which of the settings a payload asks for cannot be applied to an
	 * inherited variable. Flags, category and replication are declared by the
	 * class that owns the variable, so from a child blueprint they can only be
	 * re-stated, never changed: a request that contradicts the declaring
	 * class is unsatisfiable and is reported here instead of being dropped
	 * (dropping it is how a DSL ends up looking like it took effect). A
	 * request that matches is not a conflict. OutConflicts receives one
	 * "key=value" entry per unsatisfiable setting.
	 */
	void CollectInheritedSettingConflicts(const FBlueprintVariableLookup& Lookup,
		const TSharedPtr<FJsonObject>& Payload, TArray<FString>& OutConflicts);

	/**
	 * Converts a JSON default value into the text form the blueprint
	 * compiler expects (engine-verified): struct defaults are parsed by
	 * FBlueprintEditorUtils::PropertyValueFromString, which for FVector/
	 * FRotator wants comma separated components (rotator order
	 * Pitch,Yaw,Roll), for FTransform the pipe separated
	 * "tx,ty,tz|pitch,yaw,roll|sx,sy,sz" form and for any other struct
	 * the property text form (Prop=Value,...). Unknown struct member
	 * names are collected into OutWarnings instead of being dropped
	 * silently.
	 */
	bool BlueprintDefaultFromJsonValue(const TSharedPtr<FJsonValue>& DefaultJson, const FEdGraphPinType& PinType, FString& OutDefault, FString& OutReason, TArray<FString>& OutWarnings);

	/**
	 * How an exposeOnSpawn request relates to instanceEditable. The two are
	 * independent switches in the engine - the details panel does not couple
	 * them either (FBlueprintEditorUtils::SetBlueprintOnlyEditableFlag only
	 * ever touches CPF_DisableEditOnInstance) - and the SpawnActor pin is
	 * decided by MD_ExposeOnSpawn / CPF_ExposeOnSpawn alone
	 * (UEdGraphSchema_K2::IsPropertyExposedOnSpawn), so a lone ExposeOnSpawn
	 * works. The compiler only nudges: "Variable {0} is marked as 'Expose on
	 * Spawn' but not marked as 'Instance Editable'" (KismetCompiler.cpp,
	 * MessageLog.Warning - advisory, not an error).
	 *
	 * So this never silently ticks instanceEditable for the caller. A missing
	 * instanceEditable key is reported (the caller decides), while an explicit
	 * instanceEditable:false together with exposeOnSpawn:true contradicts
	 * itself and is refused.
	 */
	enum class EExposeOnSpawnCheck : uint8
	{
		/** No exposeOnSpawn request, or instanceEditable was also requested true. */
		Ok,
		/** exposeOnSpawn:true with no instanceEditable key - applied as asked, caller gets a hint. */
		MissingInstanceEditable,
		/** exposeOnSpawn:true plus instanceEditable:false - refused, OutReason explains. */
		Contradictory
	};
	EExposeOnSpawnCheck CheckExposeOnSpawnInstanceEditable(const TSharedPtr<FJsonObject>& Payload,
		FString& OutReason);

	/** Attaches non-fatal warnings to a response object (and the editor log). */
	void AppendWarningsToResult(const TSharedPtr<FJsonObject>& Result, const TArray<FString>& Warnings);

	/** Optional key reader: key presence decides, wrong-typed values are rejected. */
	bool TryGetOptionalBool(const TSharedPtr<FJsonObject>& Payload, const TCHAR* Key, bool& OutValue, bool& bPresent, FString& OutReason);
	bool TryGetOptionalString(const TSharedPtr<FJsonObject>& Payload, const TCHAR* Key, FString& OutValue, bool& bPresent, FString& OutReason);

	/** Replication condition text <-> enum (camelCase names round-trip). */
	bool ParseReplicationCondition(const FString& InText, ELifetimeCondition& OutCondition, FString& OutReason);
	const TCHAR* ReplicationConditionToText(ELifetimeCondition Condition);

	/** Sets or clears a single flag bit when the payload key was present. */
	bool ApplyBoolFlag(uint64& PropertyFlags, uint64 Flag, bool bEnable, bool bPresent);

	/**
	 * Type text in the vocabulary add_blueprint_variable accepts, so a
	 * reported type can be fed straight back into add.
	 */
	FString PinTypeToText(const FEdGraphPinType& PinType);
	FString PropertyTypeToText(const FProperty* Property);

	/**
	 * Inverse of PinTypeToText for add_blueprint_variable: accepts the base
	 * keywords, the reported "X[]" / "set<X>" / "map<K,V>" forms plus the
	 * C++ spellings TArray<X> / TSet<X> / TMap<K,V>. Map semantics follow
	 * the compiler: the base pin type is the key, PinValueType the value.
	 */
	bool PinTypeTextToPinType(const FString& TypeText, FEdGraphPinType& OutPinType, FString& OutReason);

	/** Response entry builders for list_blueprint_variables. */
	void AddVariableSettingsToJson(FJsonObject& Entry, uint64 PropertyFlags, ELifetimeCondition Condition,
		bool bPrivate, bool bExposeOnSpawn, const FString& DeprecatedMessage, bool bHasDeprecatedMessage,
		FName RepNotifyFunc);
	TSharedRef<FJsonObject> BlueprintVariableToJson(const FBPVariableDescription& Variable, const UClass* GeneratedClass);
	TSharedRef<FJsonObject> NativePropertyToJson(const FProperty* Property, const UClass* OwnerClass);

	// ---- Blueprint graph helpers (shared across split .cpp files) ----

	/** Same normalization the variable handlers use (package.asset form). */
	UBlueprint* ResolveBlueprint(const FString& AssetPath);

	/**
	 * Single entry point for "where does a newly created /Game asset live":
	 * strips the optional ".asset" suffix, rejects anything outside the
	 * project's content root and refuses to clobber an asset that already
	 * exists on disk.
	 *
	 * create_blueprint / create_blueprint_struct / create_blueprint_enum /
	 * create_blueprint_interface each carried their own copy of this chain;
	 * a new asset type had to copy it again, and a copy that drifted (an
	 * omitted existence check, a different prefix rule) is exactly the kind
	 * of silent divergence that lets an overwrite through or rejects a valid
	 * path. Every create_* command goes through here instead.
	 *
	 * PathExample only feeds the rejection message ("path must be a project
	 * content path like <example>"), so each command keeps its own wording.
	 */
	bool PrepareNewAssetLocation(const FString& AssetPath, const TCHAR* PathExample,
		FString& OutPackagePath, FString& OutAssetName, FString& OutReason);

	/**
	 * Single entry point for "which struct does a DataTable row-struct
	 * reference denote". Accepts the package form (/Game/Dir/FItemRow), the
	 * full object form (/Game/Dir/FItemRow.FItemRow) and native struct paths
	 * (/Script/Module.FStruct).
	 *
	 * The package form carries no object name, so a bare LoadObject on it
	 * resolves nothing - and a null there is not an error anyone sees: the
	 * DataTable is created with no RowStruct at all and every row read fails
	 * much later. Completing the path here is what makes that impossible.
	 */
	UScriptStruct* ResolveDataTableRowStruct(const FString& StructRef, FString& OutReason);

	/**
	 * Single entry point for "make a DataTable asset with this row struct" -
	 * the same UDataTableFactory path the content browser and apply_asset_ir
	 * use. The factory only assigns RowStruct on top of a plain NewObject,
	 * but keeping one call site is what stops the two from drifting apart
	 * (a row struct set on one path and forgotten on the other).
	 */
	UDataTable* CreateDataTableAsset(UPackage* Package, const FString& AssetName, UScriptStruct* RowStruct);

	/**
	 * Generic asset resolver: loads any UObject from the given asset path
	 * (e.g. /Game/Folder/MyAsset or /Game/Folder/MyAsset.MyAsset).
	 * Works for blueprints, structs, enums, input actions, data assets,
	 * widget blueprints, and any other UObject-based asset.
	 * Returns nullptr if the asset does not exist or is not loaded.
	 */
	UObject* ResolveAsset(const FString& AssetPath);

	/** Finds a node by its NodeGuid across the blueprint's editable graphs. */
	UEdGraphNode* FindNodeByGuid(UBlueprint* Blueprint, const FGuid& Guid);

	/**
	 * Fallback pin matcher: when the DSL provides generic pin names
	 * (self, A, B, C, ...), match by position index among same-direction
	 * data pins. "self" → first input data pin; "A" → second; "B" → third;
	 * also handles "ReturnValue" → first output data pin, and member
	 * names like "X"/"Y"/"Z" → matching output pin by name (already
	 * handled by FindPin, this is only a positional fallback).
	 */
	UEdGraphPin* FindPinByIndex(UEdGraphNode* Node, const FString& PinName);

	/**
	 * Session-level registry: the event name a CreateDelegate node was
	 * created with. UK2Node_CreateDelegate::HandleAnyChange clears
	 * SelectedFunctionName whenever IsValid() fails while the delegate
	 * output pin is still unconnected - which is exactly the state between
	 * add_blueprint_node and the first connect_blueprint_pins (and again
	 * during intermediate compiles that trigger source-node
	 * reconstruction). Remember the intended name so it can be restored
	 * right before any compile.
	 */
	void RememberCreateDelegateName(const FGuid& NodeGuid, const FName& FunctionName);

	/** Re-applies every remembered CreateDelegate function name that was cleared. */
	void RestoreCreateDelegateNames(UBlueprint* Blueprint);

	/**
	 * Session-level registry: DSL user-defined enum alias. The C# declaration name of a DSL enum
	 * (e.g., EState) may differ from the asset name (/Game/.../EState_B), while Blueprint DSL references
	 * the declaration name when referencing parameter/variable types. CreateEnumAsset (IR side) registers
	 * the "declaration name -> asset path" alias after enum creation; PinTypeTextToPinType falls back
	 * to the alias when resolution by asset name fails.
	 */
	void RegisterUserTypeEnumAlias(const FString& DeclaredName, const FString& AssetPath);

	/**
	 * Resolve enum asset by the alias registered above (LoadObject); returns nullptr if no alias or load fails.
	 */
	UEnum* ResolveUserTypeEnumAlias(const FString& DeclaredName);

	/**
	 * Single entry point for resolving any user-enum reference the bridge
	 * accepts, in order: /Game|/Script asset or object path (LoadObject), UEnum
	 * short name, E-prefixed short name, DSL user-enum declaration alias
	 * (RegisterUserTypeEnumAlias). The bitmask enum metadata (MD_BitmaskEnum)
	 * must carry the resolved enum's SHORT name (GetName) - the variable details
	 * panel's "Bitmask Enum" combo matches its options by enum FName, so raw
	 * asset paths or declaration names show as None. Returns nullptr when
	 * unresolvable.
	 */
	UEnum* ResolveUserEnumReference(const FString& InName);

	/**
	 * Compile + dirty, mirroring the variable commands, then harvest the
	 * per-node compiler messages into a response array so the caller can
	 * self-check (list_blueprint_graph also reports them per node).
	 */
	void CompileAndCollectDiagnostics(UBlueprint* Blueprint, TSharedPtr<FJsonObject>& Result);

	/**
	 * The single write path for a Widget Blueprint function binding. Accepts the UMG IR shape
	 * {propertyName: "Widget.Property", sourcePath: "FunctionName", bindingType: "Function"} and
	 * writes the FDelegateEditorBinding the UMG compiler turns into a runtime binding. Both the IR
	 * handler and the step command call this so the two channels cannot drift.
	 */
	bool ApplyWidgetFunctionBinding(UWidgetBlueprint* WidgetBP, const TSharedPtr<FJsonObject>& Binding,
		FString& OutReason);

	/** Scoped guard that marks a blueprint structurally modified and leaves it dirty. */
	void MarkBlueprintModified(UBlueprint* Blueprint);

	/** Checks whether a graph with the given name already exists (ubergraphs, functions, macros). */
	bool GraphNameExists(UBlueprint* Blueprint, const FString& Name);

	/** Single entry point for "which graphs does this blueprint expose", in lookup
	 *  order: ubergraph pages, function graphs, macro graphs and interface
	 *  implementation graphs.
	 *
	 *  Interface implementation graphs are registered by
	 *  FBlueprintEditorUtils::ImplementNewInterface on
	 *  ImplementedInterfaces[].Graphs only -- never on FunctionGraphs -- so any
	 *  scan limited to the three plain arrays is blind to the graphs a blueprint
	 *  gets for free by implementing an interface. Every graph lookup must go
	 *  through here: those graphs already exist and must be found, not recreated
	 *  (recreating them is what produced "found multiple functions with the same
	 *  name X" on Iface_Impl_A / Iface_Impl_B). */
	void CollectTargetableGraphs(UBlueprint* Blueprint, TArray<UEdGraph*>& Out);

	/** Function-like graphs only: FunctionGraphs plus interface implementation graphs.
	 *  Deliberately EXCLUDES macro graphs and ubergraph pages: callers such as
	 *  FindFunctionGraphPtr probe this first and fall through to the macro lookup, so
	 *  matching macros here would route a macro body down the function path and map
	 *  DSL FunctionEntry/FunctionResult onto nodes that do not exist in it. */
	void CollectFunctionLikeGraphs(UBlueprint* Blueprint, TArray<UEdGraph*>& Out);

	/**
	 * Scans a UserDefinedStruct for members whose internal VarName starts with
	 * "MemberVar_" (the auto-generated name CreateUserDefinedStruct / AddVariable
	 * assigns before RenameVariable gives it a friendly name). Such members are
	 * leftover defaults that were never properly renamed — the caller should
	 * consider deleting them. If any are found, a warning string is appended to
	 * the Warnings array.
	 */
	void CheckForDefaultMemberVars(class UUserDefinedStruct* Struct, TArray<FString>& Warnings);

	// ---- UMG property and slot plumbing (shared by set_component_property and the widget commands) ----

	/**
	 * Single entry point for "write this JSON value into this named property of this object".
	 *
	 * set_component_property used to inline this write, and the UMG domain needed it twice over:
	 * once for a widget's own properties and once for the properties of its panel slot, which is a
	 * different object (UPanelSlot) the widget command cannot reach through the SCS at all. Two
	 * copies of a value conversion always drift - one of them would keep accepting structs while the
	 * other stopped doing so - so both callers go through here instead.
	 *
	 * Objects and arrays convert through FJsonObjectConverter, scalars through the property's own
	 * ImportText, matching what the Details panel feeds the same property.
	 *
	 * OutCode carries a machine-readable failure class ("PROPERTY_NOT_FOUND", "INVALID_VALUE") so
	 * the IR layer can report the domain error instead of logging prose; OutReason is the human text.
	 */
	bool ApplyJsonValueToProperty(UObject* Target, const FString& PropertyName,
		const TSharedPtr<FJsonValue>& Value, FString& OutCode, FString& OutReason);

	/**
	 * Applies the UMG IR slot vocabulary to a panel slot object, translating each key to the
	 * member the engine actually declares on that slot class.
	 *
	 * The vocabulary and the engine do not share a namespace, and the gap is documented rather than
	 * papered over: 5.0 has no EUMGLayoutType at all (searched across UMG/Public, zero hits), so the
	 * single "align" token of the IR schema is decomposed onto HorizontalAlignment /
	 * VerticalAlignment, whose entry names are HAlign_* / VAlign_* - a bare "Left" never imports.
	 * Members are also spread unevenly over the slot classes: padding exists on every slot except
	 * UUniformGridSlot, zOrder only on UCanvasPanelSlot (the doc's Overlay entry is a 5.6 leftover),
	 * rowSpan/columnSpan/layer/nudge only on UGridSlot, sizeRule/sizeValue only on the two box
	 * slots, and the WrapBox slot carries bFillEmptySpace / bForceNewLine /
	 * FillSpanWhenLessThan instead of the doc's "wrapSize" (whose real carrier is the WrapBox
	 * panel's WrapWidth).
	 *
	 * A key the slot class does not carry is reported, not dropped: silently skipping it is how an
	 * IR ends up looking applied while the layout never changed. Each failure appends
	 * "<CODE>: <text>" to OutFailures so the caller can raise PANEL_SLOT_MISMATCH,
	 * INVALID_SLOT_ALIGN or PROPERTY_NOT_FOUND as appropriate.
	 */
	void ApplySlotProperties(UPanelSlot* Slot, const TSharedPtr<FJsonObject>& SlotProps,
		TArray<FString>& OutFailures);

	/**
	 * Inverse of ApplySlotProperties: reads a slot's engine members back into the IR slot
	 * vocabulary. Kept beside the writer on purpose - the two are one contract, and a read that
	 * invents keys the write refuses is what breaks a read-modify-write round trip.
	 */
	TSharedPtr<FJsonObject> SlotPropertiesToJson(const UPanelSlot* Slot);

	/**
	 * Write one loaded package to disk: .umap when it holds a UWorld, .uasset otherwise, falling back
	 * to mapping /Game onto the project's Content directory for a package with no disk footprint yet.
	 *
	 * This existed twice - once in front of the IR apply path, once in front of save_asset - and the two
	 * had drifted: only the IR copy reported why a save failed, so a save_asset failure answered with the
	 * bare words "SavePackage failed" while the engine had written nothing to say why. That cost two
	 * runs of guessing on Umg_SubRef_A, where the same failure reproduced with no new information.
	 * One entry point now, and its failure text carries the named result, the target file and the
	 * package's dirty state.
	 *
	 * Returns true on success; on failure OutError holds the reason.
	 */
	bool SaveLoadedPackage(UPackage* Package, FString& OutError);

	/**
	 * True when an asset occupies this package path - resident on disk, or live in memory because this
	 * session created it and has not saved it yet. Every create path asks this one function whether it
	 * would duplicate something.
	 *
	 * The memory half is not decoration. Three separate create paths previously consulted only the asset
	 * registry with bIncludeOnlyOnDiskAssets=true, so an asset made moments earlier in the same session
	 * looked free; create_blueprint then took its stale-package cleanup, destroyed and rebuilt that live
	 * asset, and the rebuilt package came out with every object carrying RF_Transient. UObject::IsAsset
	 * (Obj.cpp:2093) rejects RF_Transient, so UPackage::FindAssetInPackage resolves to nothing and
	 * UPackage::Save returns ESavePackageResult::Error without writing a word to the error device or the
	 * log - measured on Umg_SubRef_A (TestRuns/20261121_2203): engineAsset=NONE, every top-level object
	 * !not-asset, save failed in 0.000s. Refusing the duplicate create is what keeps that path unreachable.
	 *
	 * Objects awaiting collection (deleted this session but not yet garbage-collected) are deliberately
	 * not counted, which is what the registry-only check was originally protecting against.
	 *
	 * When OutReason is supplied it receives the refusal text naming the occupant.
	 */
	bool AssetAlreadyExists(const FString& PackagePath, FString* OutReason = nullptr);
}