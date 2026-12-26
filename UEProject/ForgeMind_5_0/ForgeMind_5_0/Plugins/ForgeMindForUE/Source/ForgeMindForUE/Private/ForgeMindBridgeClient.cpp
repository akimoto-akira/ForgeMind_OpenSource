// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

#include "ForgeMindBridgeClient.h"

#include "IR/ForgeMindImageEnums.h"
#include "Async/Async.h"
#include "AssetRegistry/AssetRegistryModule.h"
#include "Dom/JsonValue.h"
#include "Editor.h"
#include "Containers/Ticker.h"
#include "Misc/HotReloadInterface.h"
#include "Misc/OutputDeviceNull.h"
#include "ILiveCodingModule.h"
#include "Logging/MessageLog.h"
#include "MessageLogModule.h"
#include "ISourceControlModule.h"
#include "ISourceControlProvider.h"
#include "ISourceControlState.h"
#include "Framework/Docking/TabManager.h"
#include "Widgets/Docking/SDockTab.h"
#include "LevelEditor.h"
#include "LevelEditorViewport.h"
#include "IAssetViewport.h"
#include "Framework/Application/SlateApplication.h"
#include "Modules/ModuleManager.h"
#include "Misc/CoreDelegates.h"
#include "EdGraph/EdGraphPin.h"
#include "EdGraph/EdGraph.h"
#include "K2Node_FunctionEntry.h"
#include "K2Node_FunctionResult.h"
#include "EdGraphSchema_K2.h"
#include "Engine/Blueprint.h"
#include "Engine/BlueprintGeneratedClass.h"
#include "FileHelpers.h"
#include "Kismet2/BlueprintEditorUtils.h"
#include "Kismet2/KismetEditorUtilities.h"
// create_blueprint: UBlueprintFunctionLibrary (abstract) is a valid blueprint
// parent for Blueprint Function Library assets — see HandleCreateBlueprint.
#include "Kismet/BlueprintFunctionLibrary.h"
#include "Misc/PackageName.h"
#include "Components/ActorComponent.h"
#include "Components/SceneComponent.h"
#include "GameFramework/Actor.h"
#include "GameFramework/GameModeBase.h"
// get/set world settings: AWorldSettings of the current level
#include "GameFramework/WorldSettings.h"
// automation list/run: FAutomationTestFramework singleton and execution info
#include "Misc/AutomationTest.h"
#include "HAL/PlatformProcess.h"
#include "HAL/PlatformMisc.h"
#include "HAL/Runnable.h"
#include "HAL/RunnableThread.h"
#include "JsonObjectConverter.h"
#include "PlayInEditorDataTypes.h"
#include "Settings/LevelEditorPlaySettings.h"
// set_pie quickLaunch: resolve the local machine as the Launcher target device
#include "Interfaces/ITargetPlatform.h"
#include "Interfaces/ITargetPlatformManagerModule.h"
#include "Interfaces/ITargetDevice.h"
#include "Interfaces/TargetDeviceId.h"
#include "Subsystems/EditorActorSubsystem.h"
#include "Interfaces/IMainFrameModule.h"
#include "Misc/EngineVersion.h"
#include "Misc/FileHelper.h"
#include "Misc/Guid.h"
#include "Misc/Paths.h"
#include "Misc/Base64.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"
#include "Serialization/JsonWriter.h"
#include "SocketSubsystem.h"
#include "Sockets.h"
#include "Subsystems/AssetEditorSubsystem.h"
#include "UObject/UObjectGlobals.h"
#include "UObject/UObjectIterator.h"
#include "UObject/Package.h"
#include "UObject/UnrealType.h"
// list_editor_settings: UDeveloperSettings traversal + FColor/FLinearColor value extraction
#include "Engine/DeveloperSettings.h"
#include "Math/Color.h"
// create_blueprint: UWidgetBlueprint / UWidgetBlueprintGeneratedClass for Widget Blueprint creation
#include "WidgetBlueprint.h"
#include "Blueprint/WidgetBlueprintGeneratedClass.h"
#include "Blueprint/UserWidget.h"
#include "ForgeMindBlueprintUtils.h"
// add_action_mapping / add_axis_mapping: UInputSettings + FInputActionKeyMapping / FInputAxisKeyMapping
#include "GameFramework/InputSettings.h"
#include "GameFramework/PlayerInput.h"

#if PLATFORM_WINDOWS
#include "Windows/AllowWindowsPlatformTypes.h"
#include <bcrypt.h>
#pragma comment(lib, "bcrypt.lib")
#include "Windows/HideWindowsPlatformTypes.h"
#endif

// Defined here, declared extern in ForgeMindBlueprintUtils.h so the split
// implementation files share one category.
DEFINE_LOG_CATEGORY(LogForgeMindBridge);

namespace
{
	/** Hard cap for a single frame payload (guards against corrupt headers). */
	constexpr int32 MaxFrameBytes = 16 * 1024 * 1024;

	/** Keepalive interval - well under the host's 90s silence sweep
	 *  and well under RecvFull's 30s idle timeout so the pong response
	 *  arrives long before RecvFull gives up. */
	constexpr double KeepaliveSeconds = 10.0;

	/** Upper bound of the exponential connect backoff. */
	constexpr double MaxBackoffSeconds = 60.0;

	/** Wraps a member loop as an FRunnable for FRunnableThread::Create. */
	class FBridgeThreadTask : public FRunnable
	{
		TFunction<uint32()> Body;

	public:
		explicit FBridgeThreadTask(TFunction<uint32()> InBody)
			: Body(MoveTemp(InBody))
		{
		}

		virtual uint32 Run() override
		{
			return Body ? Body() : 0u;
		}
	};

	FString SerializeJsonObject(const TSharedRef<FJsonObject>& Object)
	{
		FString Output;
		TSharedRef<TJsonWriter<>> Writer = TJsonWriterFactory<>::Create(&Output);
		FJsonSerializer::Serialize(Object, Writer);
		return Output;
	}

	TSharedRef<FJsonObject> MakeEnvelope(const FString& Type, const FString& Name, const FString& Id = FString())
	{
		TSharedRef<FJsonObject> Envelope = MakeShared<FJsonObject>();
		Envelope->SetNumberField(TEXT("v"), 1);
		Envelope->SetStringField(TEXT("type"), Type);
		if (!Id.IsEmpty())
		{
			Envelope->SetStringField(TEXT("id"), Id);
		}
		Envelope->SetStringField(TEXT("name"), Name);
		return Envelope;
	}

	/**
	 * Converts a frame payload (raw UTF-8 bytes, NOT null-terminated) to an FString.
	 * The bytes are copied with an explicit trailing zero first: with a non-terminated
	 * buffer the string converter reads one byte past the end (StringConv.h Init passes
	 * SourceLen + 1 to Convert), which emits one spurious trailing character and breaks
	 * strict JSON parsing.
	 */
	FString PayloadToString(const TArray<uint8>& Payload, const int32 Length)
	{
		TArray<uint8> Terminated;
		Terminated.SetNumUninitialized(Length + 1);
		FMemory::Memcpy(Terminated.GetData(), Payload.GetData(), Length);
		Terminated[Length] = 0;
		return FString(FUTF8ToTCHAR(reinterpret_cast<const ANSICHAR*>(Terminated.GetData()), Length + 1).Get());
	}

	/**
	 * Builds a complete FText from host-provided information. The host only
	 * transmits the raw ingredients; the actual FText assembly happens here so
	 * the result carries proper localization identity:
	 *   - JSON string                              -> culture-invariant literal
	 *   - { stringTable, key }                     -> string table reference
	 *   - { format, args:{name:value} }            -> FText::Format result
	 *   - { text, [namespace], [key] }             -> text with gatherable identity
	 * Returns false when the payload cannot describe a text at all.
	 */
	bool TryBuildTextFromJson(const TSharedPtr<FJsonValue>& JsonValue, FText& OutText, FString& OutError)
	{
		if (!JsonValue.IsValid())
		{
			OutError = TEXT("Missing value for the FText property");
			return false;
		}

		// Plain string: a culture-invariant literal without localization identity.
		if (JsonValue->Type == EJson::String)
		{
			OutText = FText::FromString(JsonValue->AsString());
			return true;
		}

		const TSharedPtr<FJsonObject>* ObjectPtr = nullptr;
		if (JsonValue->Type != EJson::Object
			|| !JsonValue->TryGetObject(ObjectPtr) || !ObjectPtr->IsValid())
		{
			OutError = TEXT("FText value must be a string or an object "
				"({ text, [namespace], [key] }, { stringTable, key } or { format, args })");
			return false;
		}
		const TSharedRef<FJsonObject> Object = ObjectPtr->ToSharedRef();

		// String table reference - resolves against the loaded tables and
		// follows the table's translations at display time.
		FString TableId;
		FString TableKey;
		if (Object->TryGetStringField(TEXT("stringTable"), TableId))
		{
			if (!Object->TryGetStringField(TEXT("key"), TableKey) || TableKey.IsEmpty())
			{
				OutError = TEXT("FText string table value needs both 'stringTable' and 'key'");
				return false;
			}
			OutText = FText::FromStringTable(FName(*TableId), TableKey);
			return true;
		}

		// Format pattern with named arguments - each argument is itself built
		// through this converter, so nested descriptions work too.
		FString FormatPattern;
		if (Object->TryGetStringField(TEXT("format"), FormatPattern))
		{
			FFormatNamedArguments Arguments;
			const TSharedPtr<FJsonObject>* ArgsObject = nullptr;
			if (Object->TryGetObjectField(TEXT("args"), ArgsObject) && ArgsObject->IsValid())
			{
				for (const TPair<FString, TSharedPtr<FJsonValue>>& Arg : (*ArgsObject)->Values)
				{
					FText ArgumentText;
					if (!TryBuildTextFromJson(Arg.Value, ArgumentText, OutError))
					{
						return false;
					}
					Arguments.Add(Arg.Key, ArgumentText);
				}
			}
			OutText = FText::Format(FText::FromString(FormatPattern), Arguments);
			return true;
		}

		// Source text with optional localization identity. ChangeKey stamps
		// namespace/key onto the text so the localization pipeline can gather
		// and replace it; without them the result stays a literal.
		FString SourceText;
		if (!Object->TryGetStringField(TEXT("text"), SourceText))
		{
			OutError = TEXT("FText object value needs 'text', or 'stringTable'+'key', or 'format'");
			return false;
		}

		FString Namespace;
		FString Key;
		const bool bHasNamespace = Object->TryGetStringField(TEXT("namespace"), Namespace);
		const bool bHasKey = Object->TryGetStringField(TEXT("key"), Key);
		OutText = (bHasNamespace || bHasKey)
			? FText::ChangeKey(Namespace, Key, FText::FromString(SourceText))
			: FText::FromString(SourceText);
		return true;
	}
}

namespace
{
	TSharedPtr<IAssetViewport> GetActivePIEViewport()
	{
		FLevelEditorModule* LevelEditorModule = FModuleManager::GetModulePtr<FLevelEditorModule>(TEXT("LevelEditor"));
		if (LevelEditorModule == nullptr)
		{
			return nullptr;
		}
		TSharedPtr<IAssetViewport> Viewport = LevelEditorModule->GetFirstActiveViewport();
		if (!Viewport.IsValid() || !FSlateApplication::IsInitialized() ||
			!FSlateApplication::Get().FindWidgetWindow(Viewport->AsWidget()).IsValid())
		{
			return nullptr;
		}
		return Viewport;
	}

	bool ParsePlayNetMode(const FString& InMode, EPlayNetMode& OutMode)
	{
		if (InMode.Equals(TEXT("Standalone"), ESearchCase::IgnoreCase))
		{
			OutMode = EPlayNetMode::PIE_Standalone;
			return true;
		}
		if (InMode.Equals(TEXT("ListenServer"), ESearchCase::IgnoreCase))
		{
			OutMode = EPlayNetMode::PIE_ListenServer;
			return true;
		}
		if (InMode.Equals(TEXT("Client"), ESearchCase::IgnoreCase))
		{
			OutMode = EPlayNetMode::PIE_Client;
			return true;
		}
		return false;
	}

	bool SavePlayMenuSettings(bool bHasNetMode, EPlayNetMode NetMode, bool bHasPlayers, int32 NumPlayers)
	{
		ULevelEditorPlaySettings* PlaySettings = GetMutableDefault<ULevelEditorPlaySettings>();
		if (PlaySettings == nullptr)
		{
			return false;
		}
		if (bHasNetMode)
		{
			PlaySettings->SetPlayNetMode(NetMode);
		}
		if (bHasPlayers)
		{
			PlaySettings->SetPlayNumberOfClients(FMath::Clamp(NumPlayers, 1, 64));
		}
		PlaySettings->PostEditChange();
		PlaySettings->SaveConfig();
		return true;
	}
}

FForgeMindBridgeClient::FForgeMindBridgeClient()
{
	ActiveInstance() = this;

	AdvertisedCommands = { TEXT("ping"), TEXT("get_status"), TEXT("open_asset"), TEXT("exec_console"), TEXT("hot_reload"), TEXT("live_coding"), TEXT("quit_editor"), TEXT("list_class_hierarchy"), TEXT("get_current_level"), TEXT("create_level"), TEXT("set_pie"), TEXT("pie_pause"), TEXT("pie_resume"), TEXT("pie_late_join"), TEXT("pie_get_worlds"), TEXT("pie_lifecycle_subscribe"), TEXT("get_pie_processes"), TEXT("list_level_actors"), TEXT("get_actor_details"), TEXT("delete_actor"), TEXT("spawn_actor"), TEXT("set_actor_property"), TEXT("create_blueprint"), TEXT("create_blueprint_struct"), TEXT("create_blueprint_enum"), TEXT("create_blueprint_interface"), TEXT("create_data_table"), TEXT("add_struct_member"), TEXT("update_struct_member"), TEXT("remove_struct_member"), TEXT("add_enum_entry"), TEXT("update_enum_entry"), TEXT("remove_enum_entry"), TEXT("scan_assets"), TEXT("list_assets"), TEXT("get_asset_info"), TEXT("load_asset"), TEXT("asset_duplicate"), TEXT("asset_rename"), TEXT("asset_import_tasks"), TEXT("asset_import_formats"), TEXT("message_log_write"), TEXT("message_log_open"), TEXT("output_log_focus"), TEXT("config_get"), TEXT("config_set"), TEXT("source_control_is_enabled"), TEXT("source_control_query_state"), TEXT("add_blueprint_variable"), TEXT("add_event_dispatcher"), TEXT("set_blueprint_variable_default"), TEXT("update_blueprint_variable"), TEXT("list_blueprint_variables"), TEXT("remove_blueprint_variable"), TEXT("list_blueprint_graph"), TEXT("list_blueprint_catalog"), TEXT("add_blueprint_node"), TEXT("connect_blueprint_pins"), TEXT("set_pin_default_value"), TEXT("delete_blueprint_node"), TEXT("break_blueprint_pins"), TEXT("save_asset"), TEXT("reload_asset"), TEXT("delete_asset"), TEXT("create_function_graph"), TEXT("remove_function_graph"), TEXT("create_macro_graph"), TEXT("compile_blueprint"), TEXT("add_comment_box"), TEXT("move_nodes_to_comment"), TEXT("remove_nodes_from_comment"), TEXT("get_debug_output"), TEXT("get_screen_output"), TEXT("add_blueprint_component"), TEXT("list_blueprint_components"), TEXT("set_component_property"), TEXT("remove_blueprint_component"), TEXT("create_input_action"), TEXT("create_input_mapping_context"), TEXT("add_input_mapping"), TEXT("list_editor_settings"), TEXT("add_widget_child"), TEXT("remove_widget_child"), TEXT("set_widget_slot_property"), TEXT("list_widget_children"), TEXT("add_widget_binding"), TEXT("create_material"), TEXT("add_material_expression"), TEXT("connect_material_pins"), TEXT("compile_material"), TEXT("apply_asset_ir"), TEXT("get_asset_ir"), TEXT("take_screenshot"), TEXT("inspect_model_view"), TEXT("list_windows"), TEXT("set_asset_metadata"), TEXT("get_asset_metadata"), TEXT("remove_asset_metadata"), TEXT("find_asset_referencers"), TEXT("sync_browser_to_assets"), TEXT("load_level"), TEXT("save_current_level"), TEXT("save_all_dirty_levels"), TEXT("duplicate_actor"), TEXT("get_selected_level_actors"), TEXT("set_selected_level_actors"), TEXT("clear_actor_selection"), TEXT("set_actor_transform"), TEXT("set_component_transform"), TEXT("get_world_settings"), TEXT("set_world_settings_property"), TEXT("take_screenshot"), TEXT("high_res_shot"), TEXT("list_enums"), TEXT("export_texture_png"), TEXT("automation_list_tests"), TEXT("automation_run_tests"), TEXT("automation_driver_create"), TEXT("automation_driver_find"), TEXT("automation_driver_destroy"), TEXT("ir_list_steps"), TEXT("ir_set_step_param"), TEXT("ir_add_step"), TEXT("ir_remove_step") };

	RequestHandlers.Add(TEXT("ping"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandlePing(Payload); });
	RequestHandlers.Add(TEXT("get_status"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetStatus(Payload); });
	RequestHandlers.Add(TEXT("open_asset"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleOpenAsset(Payload); });
	RequestHandlers.Add(TEXT("exec_console"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleExecConsole(Payload); });
	RequestHandlers.Add(TEXT("hot_reload"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleHotReload(Payload); });
	RequestHandlers.Add(TEXT("live_coding"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleLiveCoding(Payload); });
	RequestHandlers.Add(TEXT("quit_editor"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleQuitEditor(Payload); });
	RequestHandlers.Add(TEXT("list_class_hierarchy"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListClassHierarchy(Payload); });
	RequestHandlers.Add(TEXT("list_enums"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListEnums(Payload); });
	RequestHandlers.Add(TEXT("get_current_level"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetCurrentLevel(Payload); });
	RequestHandlers.Add(TEXT("create_level"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateLevel(Payload); });
	RequestHandlers.Add(TEXT("load_level"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleLoadLevel(Payload); });
	RequestHandlers.Add(TEXT("save_current_level"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSaveCurrentLevel(Payload); });
	RequestHandlers.Add(TEXT("save_all_dirty_levels"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSaveAllDirtyLevels(Payload); });
	RequestHandlers.Add(TEXT("set_pie"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetPie(Payload); });
	RequestHandlers.Add(TEXT("pie_pause"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandlePiePause(Payload); });
	RequestHandlers.Add(TEXT("pie_resume"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandlePieResume(Payload); });
	RequestHandlers.Add(TEXT("pie_late_join"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandlePieLateJoin(Payload); });
	RequestHandlers.Add(TEXT("pie_get_worlds"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandlePieGetWorlds(Payload); });
	RequestHandlers.Add(TEXT("pie_lifecycle_subscribe"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandlePieLifecycleSubscribe(Payload); });
	RequestHandlers.Add(TEXT("get_pie_processes"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetPieProcesses(Payload); });
	RequestHandlers.Add(TEXT("list_level_actors"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListLevelActors(Payload); });
	RequestHandlers.Add(TEXT("get_actor_details"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetActorDetails(Payload); });
	RequestHandlers.Add(TEXT("delete_actor"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleDeleteActor(Payload); });
	RequestHandlers.Add(TEXT("duplicate_actor"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleDuplicateActor(Payload); });
	RequestHandlers.Add(TEXT("get_selected_level_actors"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetSelectedLevelActors(Payload); });
	RequestHandlers.Add(TEXT("set_selected_level_actors"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetSelectedLevelActors(Payload); });
	RequestHandlers.Add(TEXT("clear_actor_selection"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleClearActorSelection(Payload); });
	RequestHandlers.Add(TEXT("set_actor_transform"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetActorTransform(Payload); });
	RequestHandlers.Add(TEXT("set_component_transform"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetComponentTransform(Payload); });
	RequestHandlers.Add(TEXT("get_world_settings"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetWorldSettings(Payload); });
	RequestHandlers.Add(TEXT("set_world_settings_property"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetWorldSettingsProperty(Payload); });
	RequestHandlers.Add(TEXT("automation_list_tests"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAutomationListTests(Payload); });
	RequestHandlers.Add(TEXT("automation_run_tests"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAutomationRunTests(Payload); });
	RequestHandlers.Add(TEXT("automation_driver_create"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAutomationDriverCreate(Payload); });
	RequestHandlers.Add(TEXT("automation_driver_find"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAutomationDriverFind(Payload); });
	RequestHandlers.Add(TEXT("automation_driver_destroy"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAutomationDriverDestroy(Payload); });
	RequestHandlers.Add(TEXT("ir_list_steps"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleIrListSteps(Payload); });
	RequestHandlers.Add(TEXT("ir_set_step_param"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleIrSetStepParam(Payload); });
	RequestHandlers.Add(TEXT("ir_add_step"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleIrAddStep(Payload); });
	RequestHandlers.Add(TEXT("ir_remove_step"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleIrRemoveStep(Payload); });
	RequestHandlers.Add(TEXT("ir_move_step"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleIrMoveStep(Payload); });
	RequestHandlers.Add(TEXT("spawn_actor"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSpawnActor(Payload); });
	RequestHandlers.Add(TEXT("set_actor_property"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetActorProperty(Payload); });
	RequestHandlers.Add(TEXT("create_blueprint"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateBlueprint(Payload); });
	RequestHandlers.Add(TEXT("create_blueprint_struct"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateBlueprintStruct(Payload); });
	RequestHandlers.Add(TEXT("create_blueprint_enum"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateBlueprintEnum(Payload); });
	RequestHandlers.Add(TEXT("create_blueprint_interface"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateBlueprintInterface(Payload); });
	RequestHandlers.Add(TEXT("create_data_table"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateDataTable(Payload); });
	// Advertised since the input commands were listed, but never dispatched until now:
	// without a handler the Companion answered "Unknown command 'create_input_action'",
	// leaving Enhanced Input cases with no way to create the action asset they bind.
	RequestHandlers.Add(TEXT("create_input_action"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateInputAction(Payload); });
	RequestHandlers.Add(TEXT("create_input_mapping_context"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateInputMappingContext(Payload); });
	RequestHandlers.Add(TEXT("add_struct_member"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddStructMember(Payload); });
	RequestHandlers.Add(TEXT("update_struct_member"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleUpdateStructMember(Payload); });
	RequestHandlers.Add(TEXT("remove_struct_member"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleRemoveStructMember(Payload); });
	RequestHandlers.Add(TEXT("add_enum_entry"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddEnumEntry(Payload); });
	RequestHandlers.Add(TEXT("update_enum_entry"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleUpdateEnumEntry(Payload); });
	RequestHandlers.Add(TEXT("remove_enum_entry"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleRemoveEnumEntry(Payload); });
	RequestHandlers.Add(TEXT("scan_assets"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleScanAssets(Payload); });
	RequestHandlers.Add(TEXT("list_assets"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListAssets(Payload); });
	RequestHandlers.Add(TEXT("get_asset_info"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetAssetInfo(Payload); });
	RequestHandlers.Add(TEXT("load_asset"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleLoadAsset(Payload); });
	RequestHandlers.Add(TEXT("asset_duplicate"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAssetDuplicate(Payload); });
	RequestHandlers.Add(TEXT("asset_rename"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAssetRename(Payload); });
	RequestHandlers.Add(TEXT("asset_import_tasks"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAssetImportTasks(Payload); });
	RequestHandlers.Add(TEXT("asset_import_formats"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAssetImportFormats(Payload); });
	RequestHandlers.Add(TEXT("message_log_write"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleMessageLogWrite(Payload); });
	RequestHandlers.Add(TEXT("message_log_open"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleMessageLogOpen(Payload); });
	RequestHandlers.Add(TEXT("output_log_focus"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleOutputLogFocus(Payload); });
	RequestHandlers.Add(TEXT("config_get"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleConfigGet(Payload); });
	RequestHandlers.Add(TEXT("config_set"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleConfigSet(Payload); });
	RequestHandlers.Add(TEXT("source_control_is_enabled"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSourceControlIsEnabled(Payload); });
	RequestHandlers.Add(TEXT("source_control_query_state"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSourceControlQueryState(Payload); });
	RequestHandlers.Add(TEXT("add_blueprint_variable"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddBlueprintVariable(Payload); });
	RequestHandlers.Add(TEXT("add_event_dispatcher"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddEventDispatcher(Payload); });
	RequestHandlers.Add(TEXT("set_blueprint_variable_default"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetBlueprintVariableDefault(Payload); });
	RequestHandlers.Add(TEXT("update_blueprint_variable"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleUpdateBlueprintVariable(Payload); });
	RequestHandlers.Add(TEXT("list_blueprint_variables"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListBlueprintVariables(Payload); });
	RequestHandlers.Add(TEXT("remove_blueprint_variable"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleRemoveBlueprintVariable(Payload); });
	RequestHandlers.Add(TEXT("list_blueprint_graph"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListBlueprintGraph(Payload); });
	RequestHandlers.Add(TEXT("list_blueprint_catalog"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListBlueprintCatalog(Payload); });
	RequestHandlers.Add(TEXT("add_blueprint_node"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddBlueprintNode(Payload); });
	RequestHandlers.Add(TEXT("connect_blueprint_pins"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleConnectBlueprintPins(Payload); });
	RequestHandlers.Add(TEXT("set_pin_default_value"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetPinDefaultValue(Payload); });
	RequestHandlers.Add(TEXT("delete_blueprint_node"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleDeleteBlueprintNode(Payload); });
	RequestHandlers.Add(TEXT("break_blueprint_pins"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleBreakBlueprintPins(Payload); });
	RequestHandlers.Add(TEXT("save_asset"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSaveAsset(Payload); });
	RequestHandlers.Add(TEXT("reload_asset"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleReloadAsset(Payload); });
	RequestHandlers.Add(TEXT("delete_asset"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleDeleteAsset(Payload); });
	RequestHandlers.Add(TEXT("create_function_graph"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateFunctionGraph(Payload); });
	RequestHandlers.Add(TEXT("remove_function_graph"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleRemoveFunctionGraph(Payload); });
	RequestHandlers.Add(TEXT("create_macro_graph"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateMacroGraph(Payload); });
	RequestHandlers.Add(TEXT("compile_blueprint"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCompileBlueprint(Payload); });
	RequestHandlers.Add(TEXT("add_comment_box"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddCommentBox(Payload); });
	RequestHandlers.Add(TEXT("move_nodes_to_comment"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleMoveNodesToComment(Payload); });
	RequestHandlers.Add(TEXT("remove_nodes_from_comment"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleRemoveNodesFromComment(Payload); });
	RequestHandlers.Add(TEXT("get_debug_output"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetDebugOutput(Payload); });
	RequestHandlers.Add(TEXT("get_screen_output"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetScreenOutput(Payload); });
	RequestHandlers.Add(TEXT("add_blueprint_component"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddBlueprintComponent(Payload); });
	RequestHandlers.Add(TEXT("list_blueprint_components"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListBlueprintComponents(Payload); });
	RequestHandlers.Add(TEXT("set_component_property"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetComponentProperty(Payload); });
	RequestHandlers.Add(TEXT("remove_blueprint_component"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleRemoveBlueprintComponent(Payload); });
	RequestHandlers.Add(TEXT("list_editor_settings"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListEditorSettings(Payload); });
	RequestHandlers.Add(TEXT("add_action_mapping"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddActionMapping(Payload); });
	RequestHandlers.Add(TEXT("add_axis_mapping"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddAxisMapping(Payload); });
	RequestHandlers.Add(TEXT("add_widget_child"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddWidgetChild(Payload); });
	RequestHandlers.Add(TEXT("list_widget_children"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListWidgetChildren(Payload); });
	RequestHandlers.Add(TEXT("remove_widget_child"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleRemoveWidgetChild(Payload); });
	RequestHandlers.Add(TEXT("set_widget_slot_property"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetWidgetSlotProperty(Payload); });
	RequestHandlers.Add(TEXT("add_widget_binding"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddWidgetBinding(Payload); });
	// Material step commands: the requirement docs build a material one MCP command at a
	// time, and until now the registry had no material command at all - the batch Asset IR
	// channel was the only way in, so "Material If" died on "Unknown command
	// 'create_material'" (run 20261024_1755 / No. 74).
	RequestHandlers.Add(TEXT("create_material"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateMaterial(Payload); });
	RequestHandlers.Add(TEXT("create_material_function"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateMaterialFunction(Payload); });
	// The container a CollectionParameter node references. Without it the reference cannot
	// resolve and the hard rule reports rather than storing null, so No. 86's question 2 failed
	// on exactly that (run 20261029_1523) - the same way the material function prerequisite was
	// surfaced before create_material_function existed.
	RequestHandlers.Add(TEXT("create_material_parameter_collection"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCreateMaterialParameterCollection(Payload); });
	RequestHandlers.Add(TEXT("add_material_expression"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleAddMaterialExpression(Payload); });
	RequestHandlers.Add(TEXT("connect_material_pins"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleConnectMaterialPins(Payload); });
	RequestHandlers.Add(TEXT("compile_material"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleCompileMaterial(Payload); });
	RequestHandlers.Add(TEXT("apply_asset_ir"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleApplyAssetIR(Payload); });
	RequestHandlers.Add(TEXT("get_asset_ir"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetAssetIR(Payload); });
	RequestHandlers.Add(TEXT("take_screenshot"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleTakeScreenshot(Payload); });
	RequestHandlers.Add(TEXT("high_res_shot"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleHighResShot(Payload); });
	RequestHandlers.Add(TEXT("export_texture_png"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleExportTexturePng(Payload); });
	RequestHandlers.Add(TEXT("inspect_model_view"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleInspectModelView(Payload); });
	RequestHandlers.Add(TEXT("list_windows"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleListWindows(Payload); });
	// Asset metadata / referencer commands: the No. 162 sequence drove this
	// vocabulary and every call died on "Unknown command" - the registry had
	// the names advertised but no dispatcher behind them.
	RequestHandlers.Add(TEXT("set_asset_metadata"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSetAssetMetadata(Payload); });
	RequestHandlers.Add(TEXT("get_asset_metadata"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleGetAssetMetadata(Payload); });
	RequestHandlers.Add(TEXT("remove_asset_metadata"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleRemoveAssetMetadata(Payload); });
	RequestHandlers.Add(TEXT("find_asset_referencers"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleFindAssetReferencers(Payload); });
	RequestHandlers.Add(TEXT("sync_browser_to_assets"), [this](const TSharedPtr<FJsonObject>& Payload) { return HandleSyncBrowserToAssets(Payload); });
}

FForgeMindBridgeClient*& FForgeMindBridgeClient::ActiveInstance()
{
	static FForgeMindBridgeClient* Instance = nullptr;
	return Instance;
}

FForgeMindBridgeClient::~FForgeMindBridgeClient()
{
	if (ActiveInstance() == this)
	{
		ActiveInstance() = nullptr;
	}
	Stop();
}

void FForgeMindBridgeClient::Start()
{
	bStopping = false;
	bStopped = false;
	bConnectionLost = false;
	NextAttemptTime = FPlatformTime::Seconds(); // first attempt immediately
	PreExitHandle = FCoreDelegates::OnPreExit.AddRaw(this, &FForgeMindBridgeClient::OnPreExit);
	UE_LOG(LogForgeMindBridge, Log, TEXT("Bridge client started - will connect to the ForgeMind host when it publishes bridge.json"));
}

void FForgeMindBridgeClient::Stop()
{
	if (bStopped)
	{
		return;
	}
	bStopping = true;

	// Short grace period so a pending editor_closing frame can still flush
	const double Deadline = FPlatformTime::Seconds() + 1.0;
	while (FPlatformTime::Seconds() < Deadline)
	{
		{
			FScopeLock Lock(&SendQueueLock);
			if (SendQueue.Num() == 0)
			{
				break;
			}
		}
		FPlatformProcess::Sleep(0.02f);
	}

	TeardownConnection();
	bStopped = true;

	if (PreExitHandle.IsValid())
	{
		FCoreDelegates::OnPreExit.RemoveAll(this);
		PreExitHandle.Reset();
	}
	UE_LOG(LogForgeMindBridge, Log, TEXT("Bridge client stopped"));
}

void FForgeMindBridgeClient::OnPreExit()
{
	// Best-effort closing notice; Stop() gives it a short flush window
	QueueSend(SerializeJsonObject(MakeEnvelope(TEXT("event"), TEXT("editor_closing"))));
	Stop();
}

void FForgeMindBridgeClient::Tick(float DeltaTime)
{
	if (bStopping)
	{
		return;
	}

	// Deferred editor shutdown requested via quit_editor - the acknowledgement
	// response was queued last tick and has been flushed by the send thread.
	// RequestCloseEditor() runs the unsaved-packages prompt and may be refused
	// (save/GC/slow-task in flight, or the user cancels the save dialog).
	if (bQuitRequested)
	{
		bQuitRequested = false;
		UE_LOG(LogForgeMindBridge, Log, TEXT("quit_editor received - requesting editor close"));
		IMainFrameModule& MainFrame = FModuleManager::LoadModuleChecked<IMainFrameModule>(TEXT("MainFrame"));
		MainFrame.RequestCloseEditor();
	}

	// Connection lost reported by a worker thread - tear down and back off
	if (bConnectionLost)
	{
		bConnectionLost = false;
		HandleDisconnect();
	}

	if (!bConnected && FPlatformTime::Seconds() >= NextAttemptTime)
	{
		TryConnect();
	}

	if (!bConnected)
	{
		return;
	}

	// Keepalive keeps this session out of the host's silent-session sweep
	const double Now = FPlatformTime::Seconds();
	if (Now - LastKeepaliveTime >= KeepaliveSeconds)
	{
		LastKeepaliveTime = Now;
		QueueSend(SerializeJsonObject(MakeEnvelope(TEXT("request"), TEXT("ping"), FGuid::NewGuid().ToString(EGuidFormats::Digits))));
	}

	// Drain inbound messages on the game thread
	TArray<TSharedRef<FJsonObject>> Pending;
	{
		FScopeLock Lock(&GameQueueLock);
		Pending = MoveTemp(GameQueue);
	}
	for (const TSharedRef<FJsonObject>& Message : Pending)
	{
		FString Type = Message->GetStringField(TEXT("type"));
		if (Type == TEXT("request"))
		{
			ProcessRequest(Message);
		}
		else if (Type == TEXT("event"))
		{
			ProcessEvent(Message);
		}
		// responses - replies to our keepalive pings; nothing to do
	}
}

void FForgeMindBridgeClient::TryConnect()
{
	if (ConnectOnce())
	{
		bConnected = true;
		BackoffSeconds = 1.0;
		LastKeepaliveTime = FPlatformTime::Seconds();
		StartMessageThreads();

		// Announce ourselves once the channel is live
		QueueSend(SerializeJsonObject(MakeEnvelope(TEXT("event"), TEXT("editor_ready"))));
	}
	else
	{
		BackoffSeconds = FMath::Min(BackoffSeconds * 2.0, MaxBackoffSeconds);
	}
	NextAttemptTime = FPlatformTime::Seconds() + BackoffSeconds;
}

bool FForgeMindBridgeClient::ConnectOnce()
{
	const FDiscovery Discovery = ReadDiscovery();
	if (!Discovery.bValid)
	{
		return false; // no host published yet (or stale/corrupt file) - logged inside ReadDiscovery
	}

	ISocketSubsystem* Subsystem = ISocketSubsystem::Get(PLATFORM_SOCKETSUBSYSTEM);
	Socket = Subsystem->CreateSocket(NAME_Stream, TEXT("ForgeMindBridge"), false);
	if (Socket == nullptr)
	{
		return false;
	}

	TSharedRef<FInternetAddr> Address = Subsystem->CreateInternetAddr();
	// SetLoopbackAddress() handles byte order internally - SetIp(uint32) applies
	// htonl itself despite its header comment, so a pre-converted constant gets
	// double-swapped and silently targets a bogus external address.
	Address->SetLoopbackAddress();
	Address->SetPort(Discovery.Port);

	if (!Socket->Connect(*Address))
	{
		const ESocketErrors SocketError = Subsystem->GetLastErrorCode();
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Connect to 127.0.0.1:%d failed - error %d (%s)"),
			Discovery.Port, static_cast<int32>(SocketError), Subsystem->GetSocketError(SocketError));
		Subsystem->DestroySocket(Socket);
		Socket = nullptr;
		return false;
	}

	// Non-blocking from here on, BEFORE the handshake. The handshake runs on the
	// game thread, and RecvFull's probe Recv would block there forever on a
	// blocking socket - which is what happens when the host dies mid-frame after
	// the 4-byte length header (the 10s deadline is never reached because we
	// never come back from the syscall).
	Socket->SetNonBlocking(true);

	Token = Discovery.Token;

	// Decrypt the 20 request tokens from reserve2 so ProcessRequest can
	// validate the "rt" field on every incoming request.
	if (!Discovery.Reserve2.IsEmpty() && !Discovery.Reserve3.IsEmpty())
	{
		DecryptRequestTokens(Discovery.Reserve2, Discovery.Reserve3);
	}

	// Auth + handshake happen synchronously before the worker threads exist.
	// The host answers only the handshake; a dropped connection means bad auth.
	// UE 5.6 has no FSocket receive timeout - poll for the reply with a deadline.
	const double HandshakeDeadline = FPlatformTime::Seconds() + 10.0;

	const FString AuthJson = [&]
	{
		TSharedRef<FJsonObject> Envelope = MakeEnvelope(TEXT("request"), TEXT("auth"), TEXT("auth"));
		TSharedRef<FJsonObject> AuthPayload = MakeShared<FJsonObject>();
		AuthPayload->SetStringField(TEXT("token"), Token);
		Envelope->SetObjectField(TEXT("payload"), AuthPayload);
		return SerializeJsonObject(Envelope);
	}();

	const FString HandshakeJson = [&]
	{
		TSharedRef<FJsonObject> Envelope = MakeEnvelope(TEXT("request"), TEXT("handshake"), TEXT("handshake"));
		TSharedRef<FJsonObject> Info = MakeShared<FJsonObject>();
		Info->SetStringField(TEXT("projectFile"), FPaths::GetProjectFilePath());
		const FEngineVersion& Version = FEngineVersion::Current();
		Info->SetStringField(TEXT("engineVersion"), FString::Printf(TEXT("%u.%u.%u"), Version.GetMajor(), Version.GetMinor(), Version.GetPatch()));
		Info->SetNumberField(TEXT("pid"), FPlatformProcess::GetCurrentProcessId());
		TArray<TSharedPtr<FJsonValue>> Commands;
		for (const FString& Command : AdvertisedCommands)
		{
			Commands.Add(MakeShared<FJsonValueString>(Command));
		}
		Info->SetArrayField(TEXT("commands"), Commands);
		Envelope->SetObjectField(TEXT("payload"), Info);
		return SerializeJsonObject(Envelope);
	}();

	if (!SendFrame(AuthJson))
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Handshake failed - could not send auth frame"));
		Subsystem->DestroySocket(Socket);
		Socket = nullptr;
		return false;
	}
	if (!SendFrame(HandshakeJson))
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Handshake failed - could not send handshake frame"));
		Subsystem->DestroySocket(Socket);
		Socket = nullptr;
		return false;
	}

	// Await the handshake response frame
	uint32 Pending = 0;
	while (!Socket->HasPendingData(Pending) || Pending < 4)
	{
		if (FPlatformTime::Seconds() >= HandshakeDeadline)
		{
			UE_LOG(LogForgeMindBridge, Warning, TEXT("Handshake failed - no reply from host within 10s"));
			Subsystem->DestroySocket(Socket);
			Socket = nullptr;
			return false;
		}
		FPlatformProcess::Sleep(0.02f);
	}

	uint8 Header[4];
	if (!RecvFull(Header, sizeof(Header)))
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Handshake failed - host rejected auth or timed out"));
		Subsystem->DestroySocket(Socket);
		Socket = nullptr;
		return false;
	}
	const int32 Length = Header[0] | (Header[1] << 8) | (Header[2] << 16) | (Header[3] << 24);
	if (Length <= 0 || Length > MaxFrameBytes)
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Handshake failed - bogus reply length %d"), Length);
		Subsystem->DestroySocket(Socket);
		Socket = nullptr;
		return false;
	}
	TArray<uint8> Payload;
	Payload.SetNumUninitialized(Length);
	if (!RecvFull(Payload.GetData(), Length))
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Handshake failed - reply truncated at %d bytes"), Length);
		Subsystem->DestroySocket(Socket);
		Socket = nullptr;
		return false;
	}

	const FString ResponseJson = PayloadToString(Payload, Length);
	TSharedPtr<FJsonObject> Response;
	if (!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(ResponseJson), Response) || !Response.IsValid())
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Handshake failed - reply is not JSON: %s"), *ResponseJson.Left(200));
		Subsystem->DestroySocket(Socket);
		Socket = nullptr;
		return false;
	}

	bool bOk = Response->GetStringField(TEXT("type")) == TEXT("response")
		&& Response->GetStringField(TEXT("name")) == TEXT("handshake")
		&& !Response->HasTypedField<EJson::String>(TEXT("error"));
	if (!bOk)
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Handshake refused by host: %s"), *ResponseJson);
		Subsystem->DestroySocket(Socket);
		Socket = nullptr;
		return false;
	}

	UE_LOG(LogForgeMindBridge, Log, TEXT("Connected to ForgeMind host on 127.0.0.1:%d"), Discovery.Port);
	return true;
}

FForgeMindBridgeClient::FDiscovery FForgeMindBridgeClient::ReadDiscovery() const
{
	FDiscovery Result;

	// Use %USERPROFILE% directly .FPlatformProcess::UserHomeDir() returns the
	// engine directory (not the user profile) on some UE 5.0 configurations,
	// causing a path mismatch with the C# host which uses
	// Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).
	const FString UserProfile = FPlatformMisc::GetEnvironmentVariable(TEXT("USERPROFILE"));
	const FString Path = FPaths::Combine(UserProfile, TEXT(".forgemind"), TEXT("bridge.json"));
	FString Contents;
	if (!FFileHelper::LoadFileToString(Contents, *Path))
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Discovery failed - cannot read %s"), *Path);
		return Result;
	}

	TSharedPtr<FJsonObject> Json;
	if (!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Contents), Json) || !Json.IsValid())
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Discovery failed - %s is not valid JSON"), *Path);
		return Result;
	}

	int32 Port = 0;
	FString DiscoveredToken;
	if (!Json->TryGetNumberField(TEXT("port"), Port) || !Json->TryGetStringField(TEXT("token"), DiscoveredToken))
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Discovery failed - %s misses 'port' or 'token'"), *Path);
		return Result;
	}

	Result.Port = Port;
	Result.Token = DiscoveredToken;
	// Read reserve2 (encrypted token set) and reserve3 (AES key hex) .
	// may be absent in older bridge.json files.
	Json->TryGetStringField(TEXT("reserve2"), Result.Reserve2);
	Json->TryGetStringField(TEXT("reserve3"), Result.Reserve3);
	Result.bValid = Port > 0 && !DiscoveredToken.IsEmpty();
	return Result;
}

void FForgeMindBridgeClient::DecryptRequestTokens(const FString& Reserve2, const FString& Reserve3Hex)
{
	RequestTokenSet.Reset();

#if PLATFORM_WINDOWS
	// 1. Hex-decode the AES key (32 hex chars .16 bytes for AES-128)
	const FString HexKey = Reserve3Hex.ToLower();
	TArray<uint8> KeyBytes;
	KeyBytes.Reserve(16);
	for (int32 i = 0; i + 1 < HexKey.Len(); i += 2)
	{
		KeyBytes.Add(static_cast<uint8>(FCString::Strtoi(*HexKey.Mid(i, 2), nullptr, 16)));
	}
	if (KeyBytes.Num() < 16)
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("reserve3 hex too short (%d bytes) .token validation disabled"), KeyBytes.Num());
		return;
	}

	// 2. Base64-decode reserve2 .cipher bytes
	TArray<uint8> CipherBytes;
	if (!FBase64::Decode(Reserve2, CipherBytes) || CipherBytes.Num() == 0)
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("reserve2 base64 decode failed .token validation disabled"));
		return;
	}

	// 3. AES-128-CBC decrypt with zero IV using Windows BCrypt
	BCRYPT_ALG_HANDLE hAlg = nullptr;
	if (BCryptOpenAlgorithmProvider(&hAlg, BCRYPT_AES_ALGORITHM, nullptr, 0) != 0)
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("BCryptOpenAlgorithmProvider failed .token validation disabled"));
		return;
	}

	BCryptSetProperty(hAlg, BCRYPT_CHAINING_MODE,
		(PUCHAR)BCRYPT_CHAIN_MODE_CBC, sizeof(BCRYPT_CHAIN_MODE_CBC), 0);

	BCRYPT_KEY_HANDLE hKey = nullptr;
	NTSTATUS status = BCryptGenerateSymmetricKey(hAlg, &hKey, nullptr, 0,
		KeyBytes.GetData(), 16, 0);
	if (status != 0)
	{
		BCryptCloseAlgorithmProvider(hAlg, 0);
		UE_LOG(LogForgeMindBridge, Warning, TEXT("BCryptGenerateSymmetricKey failed (0x%08X) .token validation disabled"), status);
		return;
	}

	// Zero IV (16 bytes) .BCryptDecrypt consumes the IV, so use a copy
	uint8 IV[16] = {0};

	// First call to get the plaintext size
	DWORD PlainLen = 0;
	status = BCryptDecrypt(hKey, CipherBytes.GetData(), static_cast<ULONG>(CipherBytes.Num()),
		nullptr, IV, sizeof(IV), nullptr, 0, &PlainLen, BCRYPT_BLOCK_PADDING);
	if (status != 0)
	{
		BCryptDestroyKey(hKey);
		BCryptCloseAlgorithmProvider(hAlg, 0);
		UE_LOG(LogForgeMindBridge, Warning, TEXT("BCryptDecrypt size query failed (0x%08X) .token validation disabled"), status);
		return;
	}

	// Second call with output buffer (reset IV since it was consumed)
	TArray<uint8> PlainBytes;
	PlainBytes.SetNumUninitialized(PlainLen);
	FMemory::Memzero(IV, sizeof(IV));
	status = BCryptDecrypt(hKey, CipherBytes.GetData(), static_cast<ULONG>(CipherBytes.Num()),
		nullptr, IV, sizeof(IV), PlainBytes.GetData(), PlainLen, &PlainLen, BCRYPT_BLOCK_PADDING);

	BCryptDestroyKey(hKey);
	BCryptCloseAlgorithmProvider(hAlg, 0);

	if (status != 0)
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("BCryptDecrypt failed (0x%08X) .token validation disabled"), status);
		return;
	}

	// 4. Parse JSON array of token strings
	// Trim trailing nulls from PKCS7 padding
	int32 ActualLen = PlainLen;
	while (ActualLen > 0 && PlainBytes[ActualLen - 1] == 0)
	{
		--ActualLen;
	}
	PlainBytes.SetNum(ActualLen, false);

	const FString TokensJson = FString(UTF8_TO_TCHAR(PlainBytes.GetData()), ActualLen);
	TArray<TSharedPtr<FJsonValue>> TokenArray;
	TSharedRef<TJsonReader<>> Reader = TJsonReaderFactory<>::Create(TokensJson);
	if (!FJsonSerializer::Deserialize(Reader, TokenArray) || TokenArray.Num() == 0)
	{
		UE_LOG(LogForgeMindBridge, Warning, TEXT("Failed to parse token array from decrypted reserve2 .token validation disabled"));
		return;
	}

	for (const TSharedPtr<FJsonValue>& TokenValue : TokenArray)
	{
		if (TokenValue.IsValid() && TokenValue->Type == EJson::String)
		{
			RequestTokenSet.Add(TokenValue->AsString());
		}
	}

	UE_LOG(LogForgeMindBridge, Log, TEXT("Loaded %d request tokens from reserve2"), RequestTokenSet.Num());
#else
	UE_LOG(LogForgeMindBridge, Warning, TEXT("Request token decryption not implemented on this platform .validation disabled"));
#endif
}

void FForgeMindBridgeClient::StartMessageThreads()
{
	ReceiveThread = TSharedPtr<FRunnableThread>(FRunnableThread::Create(
		new FBridgeThreadTask([this] { return ReceiveLoop(); }), TEXT("ForgeMindBridgeRecv")));
	SendThread = TSharedPtr<FRunnableThread>(FRunnableThread::Create(
		new FBridgeThreadTask([this] { return SendLoop(); }), TEXT("ForgeMindBridgeSend")));
}

void FForgeMindBridgeClient::TeardownConnection()
{
	// Teardown order: Shutdown -> Join threads -> Close/DestroySocket.
	// FRunnableThread::Kill() defaults to bShouldWait=true, so the caller (game thread) waits until
	// the runnable returns; but the runnable may be blocked on a socket read -- the peer is dead but FIN
	// hasn't been consumed yet, RecvFull's 30s idle timeout is its only exit (observed after
	// TestRuns/20261004_1817: when MCP server closes first, the entire UE editor freezes). Calling
	// Shutdown(ReadWrite) first makes in-flight socket calls return errors immediately, so both worker
	// threads exit on the next 20ms poll cycle, and Kill() no longer blocks the game thread. The FSocket
	// object must stay alive until both threads have exited -- DestroySocket will free it.
	if (Socket != nullptr)
	{
		Socket->Shutdown(ESocketShutdownMode::ReadWrite);
	}

	if (ReceiveThread.IsValid())
	{
		ReceiveThread->Kill();
		ReceiveThread.Reset();
	}
	if (SendThread.IsValid())
	{
		SendThread->Kill();
		SendThread.Reset();
	}

	if (Socket != nullptr)
	{
		Socket->Close();
		ISocketSubsystem::Get(PLATFORM_SOCKETSUBSYSTEM)->DestroySocket(Socket);
		Socket = nullptr;
	}
	bConnected = false;
}

void FForgeMindBridgeClient::HandleDisconnect()
{
	TeardownConnection();
	BackoffSeconds = FMath::Min(BackoffSeconds * 2.0, MaxBackoffSeconds);
	NextAttemptTime = FPlatformTime::Seconds() + BackoffSeconds;

	UE_LOG(LogForgeMindBridge, Log, TEXT("Connection lost - retrying in %.0fs"), BackoffSeconds);
}

uint32 FForgeMindBridgeClient::ReceiveLoop()
{
	while (!bStopping && !bConnectionLost)
	{
		uint8 Header[4];
		if (!RecvFull(Header, sizeof(Header)))
		{
			break;
		}

		const int32 Length = Header[0] | (Header[1] << 8) | (Header[2] << 16) | (Header[3] << 24);
		if (Length <= 0 || Length > MaxFrameBytes)
		{
			UE_LOG(LogForgeMindBridge, Warning, TEXT("Received corrupt frame length %d - dropping connection"), Length);
			break;
		}

		TArray<uint8> Payload;
		Payload.SetNumUninitialized(Length);
		if (!RecvFull(Payload.GetData(), Length))
		{
			break;
		}

		const FString Json = PayloadToString(Payload, Length);
		TSharedPtr<FJsonObject> Message;
		if (FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json), Message) && Message.IsValid())
		{
			FScopeLock Lock(&GameQueueLock);
			GameQueue.Add(Message.ToSharedRef());
		}
		else
		{
			UE_LOG(LogForgeMindBridge, Verbose, TEXT("Ignoring non-JSON frame (%d bytes)"), Length);
		}
	}

	if (!bStopping)
	{
		bConnectionLost.AtomicSet(true);
	}
	return 0u;
}

uint32 FForgeMindBridgeClient::SendLoop()
{
	while (!bStopping && !bConnectionLost)
	{
		FString Json;
		{
			FScopeLock Lock(&SendQueueLock);
			if (SendQueue.Num() > 0)
			{
				Json = MoveTemp(SendQueue[0]);
				SendQueue.RemoveAt(0);
				if (SendQueue.Num() == 0)
				{
					SendQueueSignal = false;
				}
			}
		}

		if (Json.IsEmpty())
		{
			FPlatformProcess::Sleep(0.05f);
			continue;
		}

		if (!SendFrame(Json))
		{
			break;
		}
	}

	if (!bStopping)
	{
		bConnectionLost.AtomicSet(true);
	}
	return 0u;
}

bool FForgeMindBridgeClient::RecvFull(uint8* Buffer, int32 Size)
{
	// Non-blocking socket: when HasPendingData returns 0 the connection
	// may still have been closed by the peer. We must periodically call
	// Recv to detect a graceful close (Recv returns false on a closed
	// non-blocking socket). Without this probe, RecvFull would spin
	// forever in the Sleep+continue loop after the host dies.
	constexpr double RecvIdleTimeoutSeconds = 30.0;
	double IdleDeadline = FPlatformTime::Seconds() + RecvIdleTimeoutSeconds;
	int32 Received = 0;

	while (Received < Size)
	{
		if (bStopping)
		{
			return false;
		}

		uint32 Pending = 0;
		const bool bHasData = Socket->HasPendingData(Pending);

		if (bHasData && Pending == 0)
		{
			// select() reports the socket readable while FIONREAD reports 0 bytes
			// = the peer performed an orderly shutdown (FIN). This is the only
			// reliable EOF signal on UE sockets: FSocketBSD::Recv returns
			// (true, 0) for "no data yet" on a non-blocking socket (it swallows
			// WSAEWOULDBLOCK), and (false, 0) for EOF - so neither the boolean
			// nor the byte count alone can tell them apart. Without this the
			// receive thread spun until the 30s idle timeout after the MCP server
			// closed, and HandleDisconnect's ReceiveThread->Kill() (bShouldWait
			// = true) parked the game thread for exactly that long.
			UE_LOG(LogForgeMindBridge, Verbose,
				TEXT("RecvFull saw EOF (readable, 0 bytes pending) - peer closed the connection"));
			return false;
		}

		if (bHasData && Pending > 0)
		{
			int32 Read = 0;
			if (!Socket->Recv(Buffer + Received, Size - Received, Read) || Read <= 0)
			{
				return false;
			}
			Received += Read;
			IdleDeadline = FPlatformTime::Seconds() + RecvIdleTimeoutSeconds;
			continue;
		}

		// No pending data .probe the socket to detect a closed peer.
		// On a non-blocking socket with a dead connection Recv returns
		// false (SE_ConnectionClosed / SE_EWOULDBLOCK). RecvFull must
		// not loop forever waiting for data that will never arrive.
		int32 Probe = 0;
		const bool bRecvOk = Socket->Recv(Buffer + Received, Size - Received, Probe);
		if (bRecvOk && Probe > 0)
		{
			Received += Probe;
			IdleDeadline = FPlatformTime::Seconds() + RecvIdleTimeoutSeconds;
			continue;
		}
		if (!bRecvOk)
		{
			// Recv failed .could be EWOULDBLOCK (transient, keep waiting)
			// or a real error (connection reset / closed). Distinguish via
			// the socket subsystem error code.
			const ESocketErrors Err = ISocketSubsystem::Get(PLATFORM_SOCKETSUBSYSTEM)->GetLastErrorCode();
			if (Err != SE_EWOULDBLOCK && Err != SE_TRY_AGAIN)
			{
				UE_LOG(LogForgeMindBridge, Verbose,
					TEXT("RecvFull detected closed connection (error %d: %s) .aborting receive"),
					static_cast<int32>(Err),
					ISocketSubsystem::Get(PLATFORM_SOCKETSUBSYSTEM)->GetSocketError(Err));
				return false;
			}
			// EWOULDBLOCK: genuinely no data yet, keep waiting
		}

		// Check the idle timeout .if no data for 30s, the host is gone.
		if (FPlatformTime::Seconds() >= IdleDeadline)
		{
			UE_LOG(LogForgeMindBridge, Warning,
				TEXT("RecvFull timed out after %.0fs with no data .connection assumed dead"),
				RecvIdleTimeoutSeconds);
			return false;
		}

		FPlatformProcess::Sleep(0.02f);
	}
	return true;
}

bool FForgeMindBridgeClient::SendFrame(const FString& Json)
{
	if (Socket == nullptr)
	{
		return false;
	}

	const FTCHARToUTF8 Converter(*Json);
	const int32 PayloadLength = Converter.Length();
	if (PayloadLength > MaxFrameBytes)
	{
		return false;
	}

	TArray<uint8> Frame;
	Frame.SetNumUninitialized(sizeof(int32) + PayloadLength);
	Frame[0] = static_cast<uint8>(PayloadLength & 0xFF);
	Frame[1] = static_cast<uint8>((PayloadLength >> 8) & 0xFF);
	Frame[2] = static_cast<uint8>((PayloadLength >> 16) & 0xFF);
	Frame[3] = static_cast<uint8>((PayloadLength >> 24) & 0xFF);
	FMemory::Memcpy(Frame.GetData() + sizeof(int32), Converter.Get(), PayloadLength);

	// Non-blocking socket: Send may return 0 bytes (transient buffer full)
	// when the peer's receive window is closed. Distinguish transient
	// back-pressure from a dead connection by checking the socket error.
	// A hard failure (SE_NotConnected / SE_ConnectionReset / SE_EPIPE)
	// breaks the send loop immediately.
	int32 Sent = 0;
	int32 ConsecutiveZeroSends = 0;
	constexpr int32 MaxConsecutiveZeroSends = 1500; // ~30s at 0.02s per retry

	while (Sent < Frame.Num())
	{
		if (bStopping)
		{
			return false;
		}

		int32 Chunk = 0;
		const bool bSendOk = Socket->Send(Frame.GetData() + Sent, Frame.Num() - Sent, Chunk);

		if (bSendOk && Chunk > 0)
		{
			Sent += Chunk;
			ConsecutiveZeroSends = 0;
			continue;
		}

		if (!bSendOk || Chunk <= 0)
		{
			const ESocketErrors Err = ISocketSubsystem::Get(PLATFORM_SOCKETSUBSYSTEM)->GetLastErrorCode();
			if (Err == SE_EWOULDBLOCK || Err == SE_TRY_AGAIN)
			{
				// Transient: peer's receive buffer is full, retry after brief sleep
				if (++ConsecutiveZeroSends > MaxConsecutiveZeroSends)
				{
					UE_LOG(LogForgeMindBridge, Warning,
						TEXT("SendFrame timed out after %d retries -- connection assumed dead"),
						MaxConsecutiveZeroSends);
					return false;
				}
				FPlatformProcess::Sleep(0.02f);
				continue;
			}
			// Hard error: connection reset / closed / pipe broken
			UE_LOG(LogForgeMindBridge, Verbose,
				TEXT("SendFrame failed (error %d: %s) -- connection lost"),
				static_cast<int32>(Err),
				ISocketSubsystem::Get(PLATFORM_SOCKETSUBSYSTEM)->GetSocketError(Err));
			return false;
		}
	}
	return true;
}

void FForgeMindBridgeClient::QueueSend(const FString& Json)
{
	FScopeLock Lock(&SendQueueLock);
	SendQueue.Add(Json);
	SendQueueSignal.AtomicSet(true);
}

void FForgeMindBridgeClient::ProcessRequest(TSharedRef<FJsonObject> Message)
{
	const FString Id = Message->GetStringField(TEXT("id"));
	const FString Name = Message->GetStringField(TEXT("name"));

#if !UE_BUILD_SHIPPING
	// DEBUG: log incoming request
	// Dump the full payload so we can see exactly what the host sent.
	{
		FString PayloadDump;
		const TSharedPtr<FJsonObject>* PayloadPtrForDump = nullptr;
		if (Message->TryGetObjectField(TEXT("payload"), PayloadPtrForDump) && PayloadPtrForDump != nullptr)
		{
			TSharedRef<TJsonWriter<>> Writer = TJsonWriterFactory<>::Create(&PayloadDump);
			FJsonSerializer::Serialize((*PayloadPtrForDump).ToSharedRef(), Writer);
		}
		if (PayloadDump.IsEmpty())
		{
			PayloadDump = TEXT("(none)");
		}
		UE_LOG(LogForgeMindBridge, Log, TEXT("[DEBUG] Request '%s' (id=%s) payload=%s"), *Name, *Id, *PayloadDump);
	}
#endif

	// Validate request token ("rt" field) if the token set is populated.
	// Requests with missing or unknown tokens are rejected.
	if (RequestTokenSet.Num() > 0)
	{
		FString RequestToken;
		Message->TryGetStringField(TEXT("rt"), RequestToken);
		if (RequestToken.IsEmpty() || !RequestTokenSet.Contains(RequestToken))
		{
			UE_LOG(LogForgeMindBridge, Warning, TEXT("Rejecting request '%s' -- invalid request token"), *Name);
#if !UE_BUILD_SHIPPING
			UE_LOG(LogForgeMindBridge, Log, TEXT("[DEBUG] Request '%s' rejected -- token='%s'"), *Name, *RequestToken);
#endif
			TSharedRef<FJsonObject> Rejection = MakeEnvelope(TEXT("response"), Name, Id);
			Rejection->SetStringField(TEXT("error"), TEXT("Invalid request token"));
			QueueSend(SerializeJsonObject(Rejection));
			return;
		}
#if !UE_BUILD_SHIPPING
		else
		{
			UE_LOG(LogForgeMindBridge, Log, TEXT("[DEBUG] Token validated for '%s'"), *Name);
		}
#endif
	}

	// Extract payload for handler dispatch
	TSharedPtr<FJsonObject> Payload;
	const TSharedPtr<FJsonObject>* PayloadPtr = nullptr;
	if (Message->TryGetObjectField(TEXT("payload"), PayloadPtr) && PayloadPtr != nullptr)
	{
		Payload = *PayloadPtr;
	}

#if !UE_BUILD_SHIPPING
	// Log handler lookup
	const bool bHasHandler = RequestHandlers.Contains(Name);
	UE_LOG(LogForgeMindBridge, Log, TEXT("[DEBUG] Dispatching '%s' -- handler %s"), *Name, bHasHandler ? TEXT("found") : TEXT("NOT FOUND"));
	const double HandlerStartTime = FPlatformTime::Seconds();
#endif

	// Dispatch to registered handler
	TSharedPtr<FJsonObject> Result;
	FString Error;
	if (const TFunction<TSharedPtr<FJsonObject>(const TSharedPtr<FJsonObject>&)>* Handler = RequestHandlers.Find(Name))
	{
		Result = (*Handler)(Payload);
	}
	else
	{
		Error = FString::Printf(TEXT("Unknown command '%s'"), *Name);
#if !UE_BUILD_SHIPPING
		UE_LOG(LogForgeMindBridge, Log, TEXT("[DEBUG] No handler registered for '%s'"), *Name);
#endif
	}

#if !UE_BUILD_SHIPPING
	const double HandlerElapsed = FPlatformTime::Seconds() - HandlerStartTime;
#endif

	// Build response envelope
	TSharedRef<FJsonObject> Response = MakeEnvelope(TEXT("response"), Name, Id);
	if (Result.IsValid())
	{
		Response->SetObjectField(TEXT("payload"), Result);
	}
	if (!Error.IsEmpty())
	{
		Response->SetStringField(TEXT("error"), Error);
	}

#if !UE_BUILD_SHIPPING
	// DEBUG: log outgoing response
	{
		FString ResultDump;
		if (Result.IsValid())
		{

			TSharedRef<TJsonWriter<>> Writer = TJsonWriterFactory<>::Create(&ResultDump);
			FJsonSerializer::Serialize(Result.ToSharedRef(), Writer);
			// Truncate huge payloads to avoid flooding the log
			if (ResultDump.Len() > 2048)
			{
				ResultDump = ResultDump.Left(2048) + TEXT("...(truncated)");
			}
		}
		else
		{
			ResultDump = TEXT("(null)");
		}
		UE_LOG(LogForgeMindBridge, Log, TEXT("[DEBUG] Response '%s' (id=%s) took=%.3fs result=%s%s"),
			*Name, *Id, HandlerElapsed,
			*ResultDump,
			Error.IsEmpty() ? TEXT("") : *FString::Printf(TEXT(" error='%s'"), *Error));
	}
#endif

	QueueSend(SerializeJsonObject(Response));
}

void FForgeMindBridgeClient::ProcessEvent(TSharedRef<FJsonObject> Message)
{
	// Host-originated events are not part of the initial command set - log only
	UE_LOG(LogForgeMindBridge, Verbose, TEXT("Host event '%s' received"), *Message->GetStringField(TEXT("name")));
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandlePing(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	Result->SetBoolField(TEXT("pong"), true);
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleGetStatus(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	Result->SetStringField(TEXT("projectFile"), FPaths::GetProjectFilePath());
	const FEngineVersion& Version = FEngineVersion::Current();
	Result->SetStringField(TEXT("engineVersion"), FString::Printf(TEXT("%u.%u.%u"), Version.GetMajor(), Version.GetMinor(), Version.GetPatch()));
	Result->SetNumberField(TEXT("pid"), FPlatformProcess::GetCurrentProcessId());
	Result->SetBoolField(TEXT("isPlaying"), GEditor != nullptr && GEditor->PlayWorld != nullptr);
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleGetCurrentLevel(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	if (World == nullptr)
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No editor world is loaded"));
		return Result;
	}

	Result->SetBoolField(TEXT("found"), true);
	// Package path such as /Game/Maps/MyLevel; a fresh unsaved map lives in /Temp
	Result->SetStringField(TEXT("levelPath"), World->GetOutermost()->GetName());
	// Map name with any PIE prefix already stripped
	Result->SetStringField(TEXT("levelName"), World->GetMapName());
	Result->SetBoolField(TEXT("isDirty"), World->GetOutermost()->IsDirty());
	// The editor world's own WorldType is always Editor - PIE runs in a
	// separate world, so ask GEditor for it (same check as get_status).
	Result->SetBoolField(TEXT("isPlayInEditor"), GEditor->PlayWorld != nullptr);
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleCreateLevel(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString LevelPath;
	bool bOverwrite = false;
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("path"), LevelPath)
			&& !Payload->TryGetStringField(TEXT("levelPath"), LevelPath))
		|| LevelPath.IsEmpty())
	{
		Result->SetBoolField(TEXT("created"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: path (level package path, e.g. /Game/Tests/Level_Lvl)"));
		return Result;
	}
	Payload->TryGetBoolField(TEXT("overwrite"), bOverwrite);

	// Normalize: strip .umap suffix and object suffix to get package path /Game/...
	FString PackagePath = LevelPath;
	if (PackagePath.EndsWith(TEXT(".umap"), ESearchCase::IgnoreCase))
	{
		PackagePath.LeftChopInline(5);
	}
	const int32 DotIdx = PackagePath.Find(TEXT("."), ESearchCase::CaseSensitive, ESearchDir::FromEnd);
	if (DotIdx != INDEX_NONE)
	{
		PackagePath.LeftChopInline(PackagePath.Len() - DotIdx);
	}

	const FString LevelName = FPackageName::GetLongPackageAssetName(PackagePath);

	// Target level already exists -> open and reuse (idempotent); delete old asset and recreate when bOverwrite.
	if (!bOverwrite)
	{
		const FString ExistingObjectPath = PackagePath + TEXT(".") + LevelName;
		if (UWorld* ExistingWorld = LoadObject<UWorld>(nullptr, *ExistingObjectPath))
		{
			// Idempotent reuse: load as current editor level
			UEditorLoadingAndSavingUtils::LoadMap(PackagePath);
			Result->SetBoolField(TEXT("created"), false);
			Result->SetBoolField(TEXT("loaded"), true);
			Result->SetStringField(TEXT("levelPath"), PackagePath);
			Result->SetStringField(TEXT("levelName"), LevelName);
			Result->SetStringField(TEXT("reason"), TEXT("Level already exists - loaded as current level"));
			return Result;
		}
	}

	// Create empty level, save to target path, then load as current editor level.
	UWorld* NewWorld = GEditor->NewMap();
	if (NewWorld == nullptr)
	{
		Result->SetBoolField(TEXT("created"), false);
		Result->SetStringField(TEXT("reason"), TEXT("GEditor->NewMap() failed"));
		return Result;
	}
	if (!UEditorLoadingAndSavingUtils::SaveMap(NewWorld, PackagePath))
	{
		Result->SetBoolField(TEXT("created"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("SaveMap failed for '%s'"), *PackagePath));
		return Result;
	}
	// SaveMap already changed the package name to the target path; load once to ensure the editor world points to this level.
	UEditorLoadingAndSavingUtils::LoadMap(PackagePath);

	Result->SetBoolField(TEXT("created"), true);
	Result->SetBoolField(TEXT("loaded"), true);
	Result->SetStringField(TEXT("levelPath"), PackagePath);
	Result->SetStringField(TEXT("levelName"), LevelName);
	return Result;
}

// ---------------------------------------------------------------------------
// load_level
//
// Opens one map as the current editor world through the same
// UEditorLoadingAndSavingUtils::LoadMap entry create_level reuses, so both
// commands share one load path (No. 163 vocabulary). The path is normalized
// the same way: a .umap suffix or object suffix is stripped to the package
// path before the engine call.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleLoadLevel(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString LevelPath;
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("path"), LevelPath)
			&& !Payload->TryGetStringField(TEXT("levelPath"), LevelPath))
		|| LevelPath.IsEmpty())
	{
		Result->SetBoolField(TEXT("loaded"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: path (level package path, e.g. /Game/Tests/Level_Lvl)"));
		return Result;
	}

	// Same normalization as create_level: strip .umap suffix and object suffix.
	FString PackagePath = LevelPath;
	if (PackagePath.EndsWith(TEXT(".umap"), ESearchCase::IgnoreCase))
	{
		PackagePath.LeftChopInline(5);
	}
	const int32 DotIdx = PackagePath.Find(TEXT("."), ESearchCase::CaseSensitive, ESearchDir::FromEnd);
	if (DotIdx != INDEX_NONE)
	{
		PackagePath.LeftChopInline(PackagePath.Len() - DotIdx);
	}

	if (!UEditorLoadingAndSavingUtils::LoadMap(PackagePath))
	{
		Result->SetBoolField(TEXT("loaded"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("LoadMap failed for '%s' (check the log - usually the map does not exist)"), *PackagePath));
		return Result;
	}

	Result->SetBoolField(TEXT("loaded"), true);
	Result->SetStringField(TEXT("levelPath"), PackagePath);
	Result->SetStringField(TEXT("levelName"), FPackageName::GetLongPackageAssetName(PackagePath));
	return Result;
}

// ---------------------------------------------------------------------------
// save_current_level
//
// Saves the current editor world. The destination defaults to the world's own
// package path; an explicit path field overrides it (the same SaveMap entry
// create_level uses). A fresh untitled map lives in /Temp and has no
// destination to default to - the caller must supply a path in that case
// rather than the command inventing one.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSaveCurrentLevel(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	if (World == nullptr)
	{
		Result->SetBoolField(TEXT("saved"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No editor world is loaded"));
		return Result;
	}

	FString LevelPath;
	Payload.IsValid() && (Payload->TryGetStringField(TEXT("path"), LevelPath)
		|| Payload->TryGetStringField(TEXT("levelPath"), LevelPath));

	FString PackagePath = LevelPath;
	if (PackagePath.IsEmpty())
	{
		PackagePath = World->GetOutermost()->GetName();
	}
	if (PackagePath.StartsWith(TEXT("/Temp/")) || PackagePath.StartsWith(TEXT("/Game/__ExternalActors__")))
	{
		Result->SetBoolField(TEXT("saved"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(
			TEXT("Current level '%s' has no real package to save to - provide a path field (e.g. /Game/Tests/Level_Lvl)"),
			*PackagePath));
		return Result;
	}
	if (PackagePath.EndsWith(TEXT(".umap"), ESearchCase::IgnoreCase))
	{
		PackagePath.LeftChopInline(5);
	}

	if (!UEditorLoadingAndSavingUtils::SaveMap(World, PackagePath))
	{
		Result->SetBoolField(TEXT("saved"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("SaveMap failed for '%s'"), *PackagePath));
		return Result;
	}

	Result->SetBoolField(TEXT("saved"), true);
	Result->SetStringField(TEXT("levelPath"), PackagePath);
	Result->SetStringField(TEXT("levelName"), FPackageName::GetLongPackageAssetName(PackagePath));
	Result->SetBoolField(TEXT("dirty"), World->GetOutermost()->IsDirty());
	return Result;
}

// ---------------------------------------------------------------------------
// save_all_dirty_levels
//
// Saves every loaded editor world whose package is dirty. Mirrors save_asset
// all:true's sweep but for level packages: PIE and preview worlds are skipped,
// fresh /Temp maps are skipped (no destination to save to), and one failed
// level fails the whole command while still listing what failed - the same
// honest reporting save_asset all uses.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSaveAllDirtyLevels(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	TArray<UPackage*> DirtyLevelPackages;
	for (TObjectIterator<UWorld> It; It; ++It)
	{
		UWorld* World = *It;
		if (World == nullptr || World->HasAnyFlags(RF_Transient) || World->WorldType != EWorldType::Editor)
		{
			continue;
		}
		UPackage* WorldPackage = World->GetOutermost();
		if (WorldPackage == nullptr
			|| !WorldPackage->GetName().StartsWith(TEXT("/Game/"))
			|| WorldPackage->GetName().StartsWith(TEXT("/Game/__ExternalActors__"))
			|| !WorldPackage->IsDirty())
		{
			continue;
		}
		DirtyLevelPackages.AddUnique(WorldPackage);
	}

	TArray<FString> SavedPaths;
	TArray<FString> Failed;
	for (UPackage* Package : DirtyLevelPackages)
	{
		// SaveMap needs a world, not just the package; the outermost editor world
		// owning this package is found by iterating again over the (small) set.
		UWorld* OwningWorld = nullptr;
		for (TObjectIterator<UWorld> It; It; ++It)
		{
			UWorld* World = *It;
			if (World != nullptr && !World->HasAnyFlags(RF_Transient)
				&& World->WorldType == EWorldType::Editor
				&& World->GetOutermost() == Package)
			{
				OwningWorld = World;
				break;
			}
		}
		if (OwningWorld == nullptr)
		{
			Failed.Add(FString::Printf(TEXT("%s: no loaded editor world owns this dirty level package"), *Package->GetName()));
			continue;
		}
		FString Error;
		if (UEditorLoadingAndSavingUtils::SaveMap(OwningWorld, Package->GetName()))
		{
			SavedPaths.Add(Package->GetName());
		}
		else
		{
			Failed.Add(FString::Printf(TEXT("%s: SaveMap failed"), *Package->GetName()));
		}
	}

	Result->SetBoolField(TEXT("saved"), Failed.Num() == 0);
	Result->SetNumberField(TEXT("count"), SavedPaths.Num());
	TArray<TSharedPtr<FJsonValue>> PathValues;
	for (const FString& SavedPath : SavedPaths)
	{
		PathValues.Add(MakeShared<FJsonValueString>(SavedPath));
	}
	Result->SetField(TEXT("paths"), MakeShared<FJsonValueArray>(PathValues));
	if (Failed.Num() > 0)
	{
		TArray<TSharedPtr<FJsonValue>> FailedValues;
		for (const FString& Entry : Failed)
		{
			FailedValues.Add(MakeShared<FJsonValueString>(Entry));
		}
		Result->SetField(TEXT("failed"), MakeShared<FJsonValueArray>(FailedValues));
	}
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSetPie(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	if (!Payload.IsValid())
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Payload is required"));
		return Result;
	}

	const TCHAR* AllowedKeys[] = { TEXT("action"), TEXT("mode"), TEXT("numPlayers"), TEXT("startAt") };
	for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Payload->Values)
	{
		bool bAllowed = false;
		for (const TCHAR* Allowed : AllowedKeys)
		{
			if (Pair.Key.Equals(Allowed, ESearchCase::IgnoreCase))
			{
				bAllowed = true;
				break;
			}
		}
		if (!bAllowed)
		{
			Result->SetBoolField(TEXT("requested"), false);
			Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Unknown field '%s' (allowed: action, mode, numPlayers, startAt)"), *Pair.Key));
			return Result;
		}
	}

	FString Action;
	if (!Payload->TryGetStringField(TEXT("action"), Action) || Action.IsEmpty())
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: action (start, stop)"));
		return Result;
	}

	bool bWantRunning = false;
	if (Action.Equals(TEXT("start"), ESearchCase::IgnoreCase))
	{
		bWantRunning = true;
	}
	else if (!Action.Equals(TEXT("stop"), ESearchCase::IgnoreCase))
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Unknown action '%s' (valid: start, stop)"), *Action));
		return Result;
	}

	// Standalone process modes (NewProcess / Launcher) cannot be closed through
	// the PIE API in UE 5.0. Report the unsupported operation up front, before
	// the generic running check: a standalone session has no in-process
	// PlayWorld, so IsPlaySessionInProgress() is false and would otherwise
	// short-circuit to "PIE is not running". Closing PIE for those modes is
	// explicitly unsupported; the failure is the contract, not a silent no-op.
	if (!bWantRunning)
	{
		FString StopMode;
		Payload->TryGetStringField(TEXT("mode"), StopMode);
		const bool bStandaloneMode = StopMode.Equals(TEXT("standaloneGame"), ESearchCase::IgnoreCase)
			|| StopMode.Equals(TEXT("quickLaunch"), ESearchCase::IgnoreCase)
			|| StopMode.Equals(TEXT("mobilePreviewES31"), ESearchCase::IgnoreCase);
		// Only reject when the request explicitly names a standalone process
		// mode. An in-editor PIE stop carries no mode (or an in-process mode);
		// PlayWorld==nullptr is NOT a reliable standalone signal (idle editor
		// and start-up frames also have no PlayWorld).
		if (bStandaloneMode)
		{
			static const TCHAR* Unsupported = TEXT("Closing PIE is not supported for standalone process modes");
			Result->SetBoolField(TEXT("requested"), false);
			Result->SetBoolField(TEXT("isPlaying"), true);
			Result->SetStringField(TEXT("note"), Unsupported);
			Result->SetStringField(TEXT("reason"), Unsupported);
			return Result;
		}
	}

	const bool bIsPlaying = GEditor != nullptr && GEditor->IsPlaySessionInProgress();

	if (bWantRunning == bIsPlaying)
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetBoolField(TEXT("isPlaying"), bIsPlaying);
		Result->SetStringField(TEXT("note"), bIsPlaying ? TEXT("PIE is already running") : TEXT("PIE is not running"));
		return Result;
	}

	if (!bWantRunning)
	{
		// Only in-editor PIE sessions reach a supported stop.
		GEditor->RequestEndPlayMap();
		Result->SetBoolField(TEXT("requested"), true);
		Result->SetBoolField(TEXT("isPlaying"), false);
		Result->SetStringField(TEXT("note"), TEXT("PIE stop was requested; the state changes over the next frames - poll get_current_level to confirm"));
		return Result;
	}

	FRequestPlaySessionParams Params;
	FString ViewportMode = TEXT("notApplicable");
	bool bHasNetMode = false;
	EPlayNetMode NetMode = EPlayNetMode::PIE_Standalone;
	bool bNeedsActiveViewport = false;

	FString Mode;
	if (!Payload->TryGetStringField(TEXT("mode"), Mode) || Mode.IsEmpty())
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: mode"));
		return Result;
	}
	Result->SetStringField(TEXT("mode"), Mode);

	if (Mode.Equals(TEXT("selectedViewport"), ESearchCase::IgnoreCase))
	{
		Params.SessionDestination = EPlaySessionDestinationType::InProcess;
		Params.WorldType = EPlaySessionWorldType::PlayInEditor;
		ViewportMode = TEXT("selectedViewport");
		bNeedsActiveViewport = true;
	}
	else if (Mode.Equals(TEXT("newEditorWindow"), ESearchCase::IgnoreCase))
	{
		Params.SessionDestination = EPlaySessionDestinationType::InProcess;
		Params.WorldType = EPlaySessionWorldType::PlayInEditor;
		ViewportMode = TEXT("newEditorWindow");
	}
	else if (Mode.Equals(TEXT("simulate"), ESearchCase::IgnoreCase))
	{
		Params.SessionDestination = EPlaySessionDestinationType::InProcess;
		Params.WorldType = EPlaySessionWorldType::SimulateInEditor;
		ViewportMode = TEXT("selectedViewport");
		bNeedsActiveViewport = true;
	}
	else if (Mode.Equals(TEXT("standaloneGame"), ESearchCase::IgnoreCase))
	{
		Params.SessionDestination = EPlaySessionDestinationType::NewProcess;
		Params.WorldType = EPlaySessionWorldType::PlayInEditor;
	}
	else if (Mode.Equals(TEXT("mobilePreviewES31"), ESearchCase::IgnoreCase))
	{
		Params.SessionDestination = EPlaySessionDestinationType::NewProcess;
		Params.WorldType = EPlaySessionWorldType::PlayInEditor;
		Params.SessionPreviewTypeOverride = EPlaySessionPreviewType::MobilePreview;
	}
	else if (Mode.Equals(TEXT("VRPreview"), ESearchCase::IgnoreCase))
	{
		Params.SessionDestination = EPlaySessionDestinationType::InProcess;
		Params.WorldType = EPlaySessionWorldType::PlayInEditor;
		Params.SessionPreviewTypeOverride = EPlaySessionPreviewType::VRPreview;
		ViewportMode = TEXT("newEditorWindow");
	}
	else if (Mode.Equals(TEXT("quickLaunch"), ESearchCase::IgnoreCase))
	{
		// UE 5.0 asserts in UEditorEngine::RequestPlaySession when SessionDestination
		// is Launcher but LauncherTargetDevice is unset (PlayLevel.cpp:870 check).
		// The local machine is the default target when the editor starts, so resolve
		// its default launcher device. If no authorized device can be resolved,
		// report the failure through the bridge instead of crashing the editor.
		ITargetPlatformManagerModule* TargetPlatformManager =
			FModuleManager::LoadModulePtr<ITargetPlatformManagerModule>(TEXT("TargetPlatform"));
		ITargetPlatform* RunningPlatform = TargetPlatformManager != nullptr
			? TargetPlatformManager->GetRunningTargetPlatform() : nullptr;
		ITargetDevicePtr LocalDevice = RunningPlatform != nullptr
			? RunningPlatform->GetDefaultDevice() : nullptr;

		if (!LocalDevice.IsValid() || !LocalDevice->IsAuthorized() || !LocalDevice->IsConnected())
		{
			Result->SetBoolField(TEXT("requested"), false);
			Result->SetStringField(TEXT("reason"), TEXT("No authorized launcher device available for quickLaunch"));
			return Result;
		}

		const FTargetDeviceId DeviceId = LocalDevice->GetId();
		if (DeviceId.GetPlatformName().IsEmpty() || DeviceId.GetDeviceName().IsEmpty())
		{
			Result->SetBoolField(TEXT("requested"), false);
			Result->SetStringField(TEXT("reason"), TEXT("Local launcher device has an invalid device id"));
			return Result;
		}

		FRequestPlaySessionParams::FLauncherDeviceInfo DeviceInfo;
		DeviceInfo.DeviceId = DeviceId.GetPlatformName() + TEXT("@") + DeviceId.GetDeviceName();
		DeviceInfo.DeviceName = LocalDevice->GetName();

		Params.SessionDestination = EPlaySessionDestinationType::Launcher;
		Params.WorldType = EPlaySessionWorldType::PlayInEditor;
		Params.LauncherTargetDevice = DeviceInfo;
		Result->SetStringField(TEXT("launcherDeviceId"), DeviceInfo.DeviceId);
		Result->SetStringField(TEXT("launcherDeviceName"), DeviceInfo.DeviceName);
	}
	else if (ParsePlayNetMode(Mode, NetMode))
	{
		Params.SessionDestination = EPlaySessionDestinationType::InProcess;
		Params.WorldType = EPlaySessionWorldType::PlayInEditor;
		ViewportMode = TEXT("selectedViewport");
		bNeedsActiveViewport = true;
		bHasNetMode = true;
		Result->SetStringField(TEXT("netMode"), Mode);
	}
	else
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Unknown mode '%s'"), *Mode));
		return Result;
	}

	FString StartAt;
	if (Payload->TryGetStringField(TEXT("startAt"), StartAt) && !StartAt.IsEmpty())
	{
		if (StartAt.Equals(TEXT("currentCameraLocation"), ESearchCase::IgnoreCase))
		{
			bNeedsActiveViewport = true;
		}
		else if (!StartAt.Equals(TEXT("defaultPlayerStart"), ESearchCase::IgnoreCase))
		{
			Result->SetBoolField(TEXT("requested"), false);
			Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Unknown startAt '%s' (valid: currentCameraLocation, defaultPlayerStart)"), *StartAt));
			return Result;
		}
		Result->SetStringField(TEXT("startAt"), StartAt);
	}

	TSharedPtr<IAssetViewport> ActiveViewport;
	if (bNeedsActiveViewport)
	{
		ActiveViewport = GetActivePIEViewport();
		if (!ActiveViewport.IsValid())
		{
			Result->SetBoolField(TEXT("requested"), false);
			Result->SetStringField(TEXT("reason"), TEXT("Mode requires a valid active level editor viewport"));
			return Result;
		}
	}

	if (ViewportMode.Equals(TEXT("selectedViewport"), ESearchCase::IgnoreCase))
	{
		Params.DestinationSlateViewport = ActiveViewport;
	}

	if (StartAt.Equals(TEXT("currentCameraLocation"), ESearchCase::IgnoreCase))
	{
		Params.StartLocation = ActiveViewport->GetAssetViewportClient().GetViewLocation();
		Params.StartRotation = ActiveViewport->GetAssetViewportClient().GetViewRotation();
	}

	bool bHasPlayers = false;
	int32 NumPlayers = 1;
	double NumPlayersValue = 0.0;
	if (Payload->TryGetNumberField(TEXT("numPlayers"), NumPlayersValue))
	{
		bHasPlayers = true;
		NumPlayers = FMath::Clamp(FMath::RoundToInt32(NumPlayersValue), 1, 64);
		Result->SetNumberField(TEXT("numPlayers"), NumPlayers);
	}
	else if (ViewportMode.Equals(TEXT("selectedViewport"), ESearchCase::IgnoreCase))
	{
		// When mode is selectedViewport without explicit numPlayers, reset to 1
		// to prevent previous multi-client settings from spawning extra windows
		bHasPlayers = true;
		NumPlayers = 1;
	}

	if (!SavePlayMenuSettings(bHasNetMode, NetMode, bHasPlayers, NumPlayers))
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Failed to save Play menu settings"));
		return Result;
	}

	Result->SetStringField(TEXT("viewportMode"), ViewportMode);

	// The session starts over the following frames.
	GEditor->RequestPlaySession(Params);

	Result->SetBoolField(TEXT("requested"), true);
	Result->SetBoolField(TEXT("isPlaying"), bIsPlaying);
	Result->SetStringField(TEXT("note"), TEXT("PIE start was requested; the state changes over the next frames - poll get_current_level to confirm"));
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandlePiePause(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	
	if (GEditor == nullptr)
	{
		Result->SetBoolField(TEXT("paused"), false);
		Result->SetStringField(TEXT("reason"), TEXT("GEditor is not available"));
		return Result;
	}

	if (GEditor->PlayWorld == nullptr)
	{
		Result->SetBoolField(TEXT("paused"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No active PIE session"));
		return Result;
	}

	bool bSuccess = GEditor->SetPIEWorldsPaused(true);
	Result->SetBoolField(TEXT("paused"), bSuccess);
	if (!bSuccess)
	{
		Result->SetStringField(TEXT("reason"), TEXT("Failed to pause PIE worlds"));
	}
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandlePieResume(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	
	if (GEditor == nullptr)
	{
		Result->SetBoolField(TEXT("resumed"), false);
		Result->SetStringField(TEXT("reason"), TEXT("GEditor is not available"));
		return Result;
	}

	if (GEditor->PlayWorld == nullptr)
	{
		Result->SetBoolField(TEXT("resumed"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No active PIE session"));
		return Result;
	}

	bool bSuccess = GEditor->SetPIEWorldsPaused(false);
	Result->SetBoolField(TEXT("resumed"), bSuccess);
	if (!bSuccess)
	{
		Result->SetStringField(TEXT("reason"), TEXT("Failed to resume PIE worlds"));
	}
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandlePieLateJoin(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	
	if (GEditor == nullptr)
	{
		Result->SetBoolField(TEXT("joined"), false);
		Result->SetStringField(TEXT("reason"), TEXT("GEditor is not available"));
		return Result;
	}

	if (GEditor->PlayWorld == nullptr)
	{
		Result->SetBoolField(TEXT("joined"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No active PIE session"));
		return Result;
	}

	GEditor->RequestLateJoin();
	Result->SetBoolField(TEXT("joined"), true);
	Result->SetStringField(TEXT("note"), TEXT("Late join was requested; the new client will spawn over the next frames"));
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandlePieGetWorlds(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	
	if (GEditor == nullptr)
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("GEditor is not available"));
		return Result;
	}

	TArray<TSharedPtr<FJsonValue>> WorldsArray;

	// Add editor world
	FWorldContext& EditorContext = GEditor->GetEditorWorldContext();
	if (EditorContext.World() != nullptr)
	{
		TSharedPtr<FJsonObject> WorldInfo = MakeShared<FJsonObject>();
		WorldInfo->SetStringField(TEXT("type"), TEXT("Editor"));
		WorldInfo->SetStringField(TEXT("name"), EditorContext.World()->GetName());
		WorldInfo->SetNumberField(TEXT("pieInstance"), -1);
		WorldsArray.Add(MakeShared<FJsonValueObject>(WorldInfo));
	}

	// Add PIE worlds
	for (const FWorldContext& Context : GEngine->GetWorldContexts())
	{
		if (Context.WorldType == EWorldType::PIE && Context.World() != nullptr)
		{
			TSharedPtr<FJsonObject> WorldInfo = MakeShared<FJsonObject>();
			WorldInfo->SetStringField(TEXT("type"), TEXT("PIE"));
			WorldInfo->SetStringField(TEXT("name"), Context.World()->GetName());
			WorldInfo->SetNumberField(TEXT("pieInstance"), Context.PIEInstance);
			
			// Determine if this is a dedicated server
			bool bIsDedicatedServer = Context.RunAsDedicated;
			WorldInfo->SetBoolField(TEXT("isDedicatedServer"), bIsDedicatedServer);
			
			WorldsArray.Add(MakeShared<FJsonValueObject>(WorldInfo));
		}
	}

	Result->SetBoolField(TEXT("found"), true);
	Result->SetArrayField(TEXT("worlds"), WorldsArray);
	Result->SetNumberField(TEXT("count"), WorldsArray.Num());
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandlePieLifecycleSubscribe(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	
	// For now, just acknowledge the subscription request
	// The actual event forwarding would require storing delegate handles
	// and sending events back to the host when they fire
	Result->SetBoolField(TEXT("subscribed"), true);
	Result->SetStringField(TEXT("note"), TEXT("PIE lifecycle event subscription acknowledged; event forwarding not yet implemented"));
	
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleGetPieProcesses(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	
	if (GEditor == nullptr)
	{
		Result->SetBoolField(TEXT("hasStandaloneProcesses"), false);
		Result->SetStringField(TEXT("note"), TEXT("GEditor is not available"));
		return Result;
	}
	
	// IsPlayingOnLocalPCSession() may crash if processes were externally terminated
	// Return false and let the external termination handler clean up
	bool bHasStandaloneProcesses = false;
	
	// Since PlayOnLocalPCSessions is protected and IsPlayingOnLocalPCSession may be
	// unsafe after external process termination, we cannot reliably detect standalone
	// processes. The caller should track process state externally.
	Result->SetBoolField(TEXT("hasStandaloneProcesses"), bHasStandaloneProcesses);
	Result->SetStringField(TEXT("note"), TEXT("Standalone process detection disabled due to UE API limitations; track process lifecycle externally"));
	
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleOpenAsset(const TSharedPtr<FJsonObject>& Payload)
{
	FString AssetPath;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("path"), AssetPath) || AssetPath.IsEmpty())
	{
		TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
		Result->SetBoolField(TEXT("opened"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Missing 'path' payload field"));
		return Result;
	}

	UObject* Asset = LoadObject<UObject>(nullptr, *AssetPath);
	bool bOpened = false;
	if (Asset != nullptr && GEditor != nullptr)
	{
		UAssetEditorSubsystem* AssetEditor = GEditor->GetEditorSubsystem<UAssetEditorSubsystem>();
		bOpened = AssetEditor != nullptr && AssetEditor->OpenEditorForAsset(Asset);
	}

	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	Result->SetBoolField(TEXT("opened"), bOpened);
	Result->SetStringField(TEXT("path"), AssetPath);
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleExecConsole(const TSharedPtr<FJsonObject>& Payload)
{
	FString Command;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("command"), Command) || Command.IsEmpty())
	{
		TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
		Result->SetBoolField(TEXT("executed"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Missing 'command' payload field"));
		return Result;
	}

	if (GEditor != nullptr)
	{
		GEditor->Exec(nullptr, *Command, *GLog);
	}

	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	Result->SetBoolField(TEXT("executed"), true);
	Result->SetStringField(TEXT("command"), Command);
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleMessageLogWrite(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString Message;
	FString Verbosity;
	if (!Payload.IsValid()
		|| !Payload->TryGetStringField(TEXT("message"), Message)
		|| Message.IsEmpty())
	{
		Result->SetBoolField(TEXT("written"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: message"));
		return Result;
	}

	Payload->TryGetStringField(TEXT("verbosity"), Verbosity);
	EMessageSeverity::Type Severity = EMessageSeverity::Info;
	if (Verbosity.Equals(TEXT("Warning"), ESearchCase::IgnoreCase))
		Severity = EMessageSeverity::Warning;
	else if (Verbosity.Equals(TEXT("Error"), ESearchCase::IgnoreCase))
		Severity = EMessageSeverity::Error;
	else if (Verbosity.Equals(TEXT("CriticalError"), ESearchCase::IgnoreCase))
		Severity = EMessageSeverity::CriticalError;
	else if (Verbosity.Equals(TEXT("PerformanceWarning"), ESearchCase::IgnoreCase))
		Severity = EMessageSeverity::PerformanceWarning;

	FMessageLog Log(TEXT("ForgeMind"));
	Log.Message(Severity, FText::FromString(Message));

	Result->SetBoolField(TEXT("written"), true);
	Result->SetStringField(TEXT("message"), Message);
	Result->SetStringField(TEXT("verbosity"), Verbosity.IsEmpty() ? TEXT("Log") : Verbosity);
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleMessageLogOpen(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FMessageLogModule& Module = FModuleManager::LoadModuleChecked<FMessageLogModule>(TEXT("MessageLog"));
	// OpenMessageLog is a no-op when no root window exists (headless), so report
	// whether a window is available rather than claiming the tab opened.
	const bool bCanOpen = FSlateApplication::IsInitialized()
		&& FGlobalTabmanager::Get()->GetRootWindow().IsValid();
	if (bCanOpen)
	{
		Module.OpenMessageLog(TEXT("ForgeMind"));
	}

	Result->SetBoolField(TEXT("opened"), bCanOpen);
	Result->SetStringField(TEXT("logName"), TEXT("ForgeMind"));
	if (!bCanOpen)
	{
		Result->SetStringField(TEXT("reason"), TEXT("No root window; Message Log tab cannot be invoked"));
	}
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleOutputLogFocus(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	const bool bCanFocus = FSlateApplication::IsInitialized()
		&& FGlobalTabmanager::Get()->GetRootWindow().IsValid();
	if (!bCanFocus)
	{
		Result->SetBoolField(TEXT("focused"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No root window; Output Log tab cannot be invoked"));
		return Result;
	}

	// Invoke the Output Log tab (brings it to front and focuses it). Focusing the
	// console input box specifically needs the widget instance, which is private
	// to FOutputLogModule; invoking the tab is the public, stable equivalent.
	TSharedPtr<SDockTab> LogTab = FGlobalTabmanager::Get()->TryInvokeTab(FTabId(FName(TEXT("OutputLog"))));
	const bool bFocused = LogTab.IsValid();
	Result->SetBoolField(TEXT("focused"), bFocused);
	if (!bFocused)
	{
		Result->SetStringField(TEXT("reason"), TEXT("Output Log tab could not be invoked"));
	}
	return Result;
}

// Resolves a setting object + property by class name. UE 5.0 has two flavours
// of settings classes: UDeveloperSettings subclasses (listed by
// list_editor_settings) and plain UObject subclasses declared with
// UCLASS(config=...) such as ULevelEditorPlaySettings and
// UProjectPackagingSettings. Both are reachable through their CDO; requiring
// UDeveloperSettings would reject the latter. A class is treated as a setting
// object when it carries a config file name (ClassConfigName != NAME_None).
static UObject* ResolveSettingObject(const FString& ClassName, FString& OutReason)
{
	for (TObjectIterator<UClass> It; It; ++It)
	{
		UClass* Class = *It;
		if (Class == nullptr || Class->ClassConfigName == NAME_None)
			continue;
		if (!Class->GetName().Equals(ClassName, ESearchCase::IgnoreCase))
			continue;
		return Class->GetDefaultObject(/*bNative*/ false);
	}
	OutReason = FString::Printf(TEXT("No config-backed UObject class named '%s'"), *ClassName);
	return nullptr;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleConfigGet(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ClassName;
	FString PropertyName;
	if (!Payload.IsValid()
		|| !Payload->TryGetStringField(TEXT("className"), ClassName)
		|| !Payload->TryGetStringField(TEXT("propertyName"), PropertyName)
		|| ClassName.IsEmpty() || PropertyName.IsEmpty())
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: className, propertyName"));
		return Result;
	}

	FString Reason;
	UObject* SettingsObject = ResolveSettingObject(ClassName, Reason);
	if (SettingsObject == nullptr)
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), Reason);
		return Result;
	}

	FProperty* Property = FindFProperty<FProperty>(SettingsObject->GetClass(), FName(*PropertyName));
	if (Property == nullptr)
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Property '%s' not found on '%s'"), *PropertyName, *ClassName));
		return Result;
	}

	FString Value;
	Property->ExportText_InContainer(0, Value, SettingsObject, SettingsObject, SettingsObject, PPF_None);

	Result->SetBoolField(TEXT("found"), true);
	Result->SetStringField(TEXT("className"), ClassName);
	Result->SetStringField(TEXT("propertyName"), PropertyName);
	Result->SetStringField(TEXT("value"), Value);
	Result->SetStringField(TEXT("type"), Property->GetClass()->GetName());
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleConfigSet(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ClassName;
	FString PropertyName;
	FString Value;
	if (!Payload.IsValid()
		|| !Payload->TryGetStringField(TEXT("className"), ClassName)
		|| !Payload->TryGetStringField(TEXT("propertyName"), PropertyName)
		|| !Payload->TryGetStringField(TEXT("value"), Value)
		|| ClassName.IsEmpty() || PropertyName.IsEmpty())
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: className, propertyName, value"));
		return Result;
	}

	FString Reason;
	UObject* SettingsObject = ResolveSettingObject(ClassName, Reason);
	if (SettingsObject == nullptr)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), Reason);
		return Result;
	}

	FProperty* Property = FindFProperty<FProperty>(SettingsObject->GetClass(), FName(*PropertyName));
	if (Property == nullptr)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Property '%s' not found on '%s'"), *PropertyName, *ClassName));
		return Result;
	}

	void* ValuePtr = Property->ContainerPtrToValuePtr<void>(SettingsObject);
	const TCHAR* Error = Property->ImportText(*Value, ValuePtr, PPF_None, SettingsObject);
	if (Error == nullptr)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Could not parse value '%s' for '%s'"), *Value, *PropertyName));
		return Result;
	}

	// Persist through the settings object's own config file, matching how the
	// editor writes UDeveloperSettings changes.
	SettingsObject->SaveConfig();

	FString ReadBack;
	Property->ExportText_InContainer(0, ReadBack, SettingsObject, SettingsObject, SettingsObject, PPF_None);

	Result->SetBoolField(TEXT("set"), true);
	Result->SetStringField(TEXT("className"), ClassName);
	Result->SetStringField(TEXT("propertyName"), PropertyName);
	Result->SetStringField(TEXT("value"), ReadBack);
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSourceControlIsEnabled(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	ISourceControlModule& Module = FModuleManager::GetModuleChecked<ISourceControlModule>(TEXT("SourceControl"));
	const bool bModuleEnabled = Module.IsEnabled();
	ISourceControlProvider& Provider = Module.GetProvider();
	const bool bProviderEnabled = Provider.IsEnabled();

	// "queried" says the query itself succeeded; "enabled" is only the result,
	// which may legitimately be false when no provider is configured.
	Result->SetBoolField(TEXT("queried"), true);
	Result->SetBoolField(TEXT("enabled"), bModuleEnabled && bProviderEnabled);
	Result->SetBoolField(TEXT("moduleEnabled"), bModuleEnabled);
	Result->SetBoolField(TEXT("providerEnabled"), bProviderEnabled);
	Result->SetStringField(TEXT("providerName"), Provider.GetName().ToString());
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSourceControlQueryState(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString File;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("file"), File) || File.IsEmpty())
	{
		Result->SetBoolField(TEXT("queried"), false);
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: file (path to a file under source control)"));
		return Result;
	}

	ISourceControlModule& Module = FModuleManager::GetModuleChecked<ISourceControlModule>(TEXT("SourceControl"));
	if (!Module.IsEnabled() || !Module.GetProvider().IsEnabled())
	{
		// The query ran and produced a definite answer: no provider, so no state.
		Result->SetBoolField(TEXT("queried"), true);
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Source control is not enabled; no state can be queried"));
		return Result;
	}

	ISourceControlProvider& Provider = Module.GetProvider();
	FSourceControlStatePtr State = Provider.GetState(File, EStateCacheUsage::ForceUpdate);
	if (!State.IsValid())
	{
		Result->SetBoolField(TEXT("queried"), true);
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No source control state for '%s'"), *File));
		return Result;
	}

	Result->SetBoolField(TEXT("queried"), true);
	Result->SetBoolField(TEXT("found"), State->IsSourceControlled());
	Result->SetStringField(TEXT("file"), File);
	Result->SetBoolField(TEXT("checkedOut"), State->IsCheckedOut());
	Result->SetBoolField(TEXT("modified"), State->IsModified());
	Result->SetBoolField(TEXT("added"), State->IsAdded());
	Result->SetBoolField(TEXT("unknown"), State->IsUnknown());
	Result->SetBoolField(TEXT("ignored"), State->IsIgnored());
	Result->SetStringField(TEXT("state"), State->IsUnknown() ? TEXT("Unknown")
		: State->IsIgnored() ? TEXT("Ignored")
		: State->IsAdded() ? TEXT("Added")
		: State->IsModified() ? TEXT("Modified")
		: State->IsCheckedOut() ? TEXT("CheckedOut")
		: State->IsSourceControlled() ? TEXT("Clean") : TEXT("NotControlled"));
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleHotReload(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ModuleName;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("module"), ModuleName) || ModuleName.IsEmpty())
	{
		Result->SetBoolField(TEXT("reloaded"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: module"));
		return Result;
	}

	// The module being recompiled may be this bridge's own module. Running the
	// reload synchronously would unload the code executing this handler, so the
	// response goes out first and the reload is scheduled on a later tick.
	IHotReloadInterface* HotReload = IHotReloadInterface::GetPtr();
	if (HotReload == nullptr)
	{
		Result->SetBoolField(TEXT("reloaded"), false);
		Result->SetStringField(TEXT("reason"), TEXT("HotReload module is not available"));
		return Result;
	}

	if (HotReload->IsCurrentlyCompiling())
	{
		Result->SetBoolField(TEXT("reloaded"), false);
		Result->SetStringField(TEXT("reason"), TEXT("A compilation is already in progress"));
		return Result;
	}

	// Live Coding rejects RecompileModule outright; disable it for this session
	// so the requested module can actually be recompiled and reloaded.
	bool bLiveCodingDisabled = false;
	ILiveCodingModule* LiveCoding = FModuleManager::GetModulePtr<ILiveCodingModule>(LIVE_CODING_MODULE_NAME);
	if (LiveCoding != nullptr && LiveCoding->IsEnabledForSession())
	{
		LiveCoding->EnableForSession(false);
		bLiveCodingDisabled = true;
	}

	const FName ModuleFName(*ModuleName);
	FTSTicker::GetCoreTicker().AddTicker(FTickerDelegate::CreateLambda([ModuleFName](float /*DeltaTime*/) -> bool
	{
		IHotReloadInterface* ReloadInterface = IHotReloadInterface::GetPtr();
		if (ReloadInterface != nullptr)
		{
			FOutputDeviceNull Ar;
			ReloadInterface->RecompileModule(
				ModuleFName,
				Ar,
				ERecompileModuleFlags::ReloadAfterRecompile | ERecompileModuleFlags::FailIfGeneratedCodeChanges);
		}
		// One-shot: returning false removes the ticker.
		return false;
	}), 2.0f);

	Result->SetBoolField(TEXT("reloaded"), true);
	Result->SetStringField(TEXT("module"), ModuleName);
	Result->SetBoolField(TEXT("liveCodingDisabled"), bLiveCodingDisabled);
	Result->SetStringField(TEXT("note"), TEXT("Module recompilation scheduled; reload happens on a later tick"));
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleLiveCoding(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString Action;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("action"), Action) || Action.IsEmpty())
	{
		Result->SetBoolField(TEXT("compiled"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: action (compile)"));
		return Result;
	}

	if (!Action.Equals(TEXT("compile"), ESearchCase::IgnoreCase))
	{
		Result->SetBoolField(TEXT("compiled"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Unknown action '%s' (valid: compile)"), *Action));
		return Result;
	}

	ILiveCodingModule* LiveCoding = FModuleManager::GetModulePtr<ILiveCodingModule>(LIVE_CODING_MODULE_NAME);
	if (LiveCoding == nullptr)
	{
		Result->SetBoolField(TEXT("compiled"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Live Coding module is not available"));
		return Result;
	}

	// Compile(WaitForCompletion) enables Live Coding for the session if needed,
	// triggers the recompile, waits for the patch to be applied, and reports the
	// concrete outcome through ELiveCodingCompileResult.
	ELiveCodingCompileResult CompileResult = ELiveCodingCompileResult::NotStarted;
	bool bRequested = LiveCoding->Compile(ELiveCodingCompileFlags::WaitForCompletion, &CompileResult);

	FString ResultText;
	switch (CompileResult)
	{
	case ELiveCodingCompileResult::Success:     ResultText = TEXT("Success"); break;
	case ELiveCodingCompileResult::NoChanges:   ResultText = TEXT("NoChanges"); break;
	case ELiveCodingCompileResult::InProgress:  ResultText = TEXT("InProgress"); break;
	case ELiveCodingCompileResult::CompileStillActive: ResultText = TEXT("CompileStillActive"); break;
	case ELiveCodingCompileResult::NotStarted:  ResultText = TEXT("NotStarted"); break;
	case ELiveCodingCompileResult::Failure:     ResultText = TEXT("Failure"); break;
	case ELiveCodingCompileResult::Cancelled:   ResultText = TEXT("Cancelled"); break;
	default:                                   ResultText = TEXT("Unknown"); break;
	}

	Result->SetStringField(TEXT("result"), ResultText);
	Result->SetBoolField(TEXT("enabledForSession"), LiveCoding->IsEnabledForSession());

	// A patch with no source changes still completes successfully; only a real
	// failure or a compile that could not start is reported as compiled=false.
	bool bCompiled = bRequested &&
		(CompileResult == ELiveCodingCompileResult::Success || CompileResult == ELiveCodingCompileResult::NoChanges);
	Result->SetBoolField(TEXT("compiled"), bCompiled);
	if (!bCompiled)
	{
		Result->SetStringField(TEXT("reason"), FString::Printf(
			TEXT("Live Coding compile did not complete successfully (result=%s, requested=%s)"),
			*ResultText, bRequested ? TEXT("true") : TEXT("false")));
	}

	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleQuitEditor(const TSharedPtr<FJsonObject>& Payload)
{
	// Plugin-initiated graceful shutdown: same path as closing the main window
	// (unsaved-package prompt, debugger/GC/slow-task guards). Never a host-side
	// process kill. The close itself is deferred to the next tick so this
	// acknowledgement reaches the host before the editor starts shutting down.
	bQuitRequested.AtomicSet(true);

	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	Result->SetBoolField(TEXT("exitRequested"), true);
	Result->SetStringField(TEXT("note"), TEXT("Editor close starts on the next frame; if unsaved assets exist a prompt appears and the editor only proceeds to unload after the user decides (cancelling keeps it running), otherwise it unloads directly"));
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleListEnums(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	TArray<TSharedPtr<FJsonValue>> Enums;
	for (const FForgeMindImageEnums::FEntry& Entry : FForgeMindImageEnums::All())
	{
		UEnum* Type = Entry.GetType();
		if (Type == nullptr)
		{
			continue;
		}
		TSharedRef<FJsonObject> Desc = MakeShared<FJsonObject>();
		Desc->SetStringField(TEXT("name"), Entry.Name);
		Desc->SetStringField(TEXT("parameter"), Entry.Parameter);
		TArray<TSharedPtr<FJsonValue>> Members;
		for (int32 i = 0; i < Type->NumEnums(); ++i)
		{
			const FString MemberName = Type->GetNameStringByIndex(i);
			// Skip UENUM's generated MAX sentinel, not a user-facing value.
			if (MemberName.EndsWith(TEXT("_MAX")))
			{
				continue;
			}
			TSharedRef<FJsonObject> Member = MakeShared<FJsonObject>();
			Member->SetStringField(TEXT("name"), MemberName);
			const FString Display = Type->GetMetaData(TEXT("DisplayName"), i);
			Member->SetStringField(TEXT("displayName"), Display.IsEmpty() ? MemberName : Display);
			Member->SetNumberField(TEXT("value"), Type->GetValueByIndex(i));
			Members.Add(MakeShared<FJsonValueObject>(Member));
		}
		Desc->SetArrayField(TEXT("members"), Members);
		Enums.Add(MakeShared<FJsonValueObject>(Desc));
	}
	Result->SetBoolField(TEXT("found"), true);
	Result->SetNumberField(TEXT("count"), Enums.Num());
	Result->SetArrayField(TEXT("enums"), Enums);
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleListClassHierarchy(const TSharedPtr<FJsonObject>& Payload)
{
	FString ClassName;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("class"), ClassName) || ClassName.IsEmpty())
	{
		TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Missing 'class' payload field"));
		return Result;
	}

	double ParentDepth = 0.0;
	double ChildDepth = 0.0;
	// Absent depth fields fall back to useful defaults: parents walk up to
	// the UObject cap (chains are short anyway), children get one level.
	// An explicitly passed 0 still means "skip that direction".
	const bool bHasParentLevels = Payload->TryGetNumberField(TEXT("parentLevels"), ParentDepth);
	const bool bHasChildLevels = Payload->TryGetNumberField(TEXT("childLevels"), ChildDepth);
	const int32 ParentLevels = bHasParentLevels ? FMath::Max(0, FMath::RoundToInt32(ParentDepth)) : INT32_MAX;
	const int32 ChildLevels = bHasChildLevels ? FMath::Max(0, FMath::RoundToInt32(ChildDepth)) : 1;

	// Reflection classes carry no namespace; tolerate the C++ type prefix
	// (AActor -> Actor) since class objects are registered without it.
	bool bPrefixStripped = false;
	UClass* Class = ForgeMindFindFirstObject<UClass>(*ClassName);
	if (Class == nullptr && ClassName.Len() > 1 && (ClassName[0] == 'U' || ClassName[0] == 'A' || ClassName[0] == 'F'))
	{
		Class = ForgeMindFindFirstObject<UClass>(*ClassName.RightChop(1));
		bPrefixStripped = Class != nullptr;
	}

	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	if (Class == nullptr)
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("class"), ClassName);
		Result->SetStringField(TEXT("reason"), TEXT("No UClass with that reflection name is loaded"));
		return Result;
	}

	// Parents: nearest first. UObject is the top of the world relevant to
	// Blueprint - even if C++ reflection could expose anything above it, it is
	// never reported.
	TArray<TSharedPtr<FJsonValue>> Parents;
	UClass* Super = Class->GetSuperClass();
	for (int32 Depth = 0; Super != nullptr && Depth < ParentLevels; ++Depth)
	{
		Parents.Add(MakeShared<FJsonValueString>(Super->GetName()));
		if (Super == UObject::StaticClass())
		{
			break;
		}
		Super = Super->GetSuperClass();
	}

	// Children: breadth-first over every loaded UClass (native and Blueprint
	// generated alike), level by level, names sorted for stable output.
	TArray<TSharedPtr<FJsonValue>> Children;
	TArray<UClass*> CurrentLevel;
	CurrentLevel.Add(Class);
	for (int32 Depth = 1; Depth <= ChildLevels && CurrentLevel.Num() > 0; ++Depth)
	{
		TArray<UClass*> NextLevel;
		for (TObjectIterator<UClass> It; It; ++It)
		{
			UClass* Candidate = *It;
			if (Candidate->GetSuperClass() != nullptr && CurrentLevel.Contains(Candidate->GetSuperClass()))
			{
				NextLevel.Add(Candidate);
			}
		}
		NextLevel.Sort([](UClass& Lhs, UClass& Rhs) { return Lhs.GetName() < Rhs.GetName(); });
		for (UClass* Child : NextLevel)
		{
			TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
			Entry->SetNumberField(TEXT("depth"), Depth);
			Entry->SetStringField(TEXT("name"), Child->GetName());
			Children.Add(MakeShared<FJsonValueObject>(Entry));
		}
		CurrentLevel = MoveTemp(NextLevel);
	}

	Result->SetBoolField(TEXT("found"), true);
	Result->SetStringField(TEXT("class"), ClassName);
	Result->SetStringField(TEXT("reflectionName"), Class->GetName());
	if (bPrefixStripped)
	{
		Result->SetStringField(TEXT("note"), FString::Printf(
			TEXT("UE reflection names drop the C++ type prefix - '%s' is registered as '%s'"),
			*ClassName, *Class->GetName()));
	}
	Result->SetArrayField(TEXT("parents"), Parents);
	Result->SetArrayField(TEXT("children"), Children);
	Result->SetNumberField(TEXT("childCount"), Children.Num());
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleListLevelActors(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	ULevel* Level = World != nullptr ? World->GetCurrentLevel() : nullptr;
	if (Level == nullptr)
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No editor world is loaded"));
		return Result;
	}

	TArray<TSharedPtr<FJsonValue>> Actors;
	Actors.Reserve(Level->Actors.Num());
	for (const TObjectPtr<AActor>& Actor : Level->Actors)
	{
		if (!IsValid(Actor))
		{
			continue;
		}
		TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
		Entry->SetStringField(TEXT("name"), Actor->GetName());
		Entry->SetStringField(TEXT("type"), Actor->GetClass()->GetName());
		Actors.Add(MakeShared<FJsonValueObject>(Entry));
	}

	Result->SetBoolField(TEXT("found"), true);
	Result->SetNumberField(TEXT("count"), Actors.Num());
	Result->SetArrayField(TEXT("actors"), Actors);
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleGetActorDetails(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ActorName;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("name"), ActorName) || ActorName.IsEmpty())
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Missing required field: name (get exact names via list_level_actors)"));
		return Result;
	}

	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	ULevel* Level = World != nullptr ? World->GetCurrentLevel() : nullptr;

	AActor* Actor = nullptr;
	if (Level != nullptr)
	{
		for (const TObjectPtr<AActor>& Candidate : Level->Actors)
		{
			if (IsValid(Candidate) && Candidate->GetName() == ActorName)
			{
				Actor = Candidate;
				break;
			}
		}
	}

	if (Actor == nullptr)
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No actor named '%s' in the current level"), *ActorName));
		return Result;
	}

	Result->SetBoolField(TEXT("found"), true);
	Result->SetStringField(TEXT("name"), Actor->GetName());
	Result->SetStringField(TEXT("type"), Actor->GetClass()->GetName());

	// Properties = actor-layer properties + root component properties.
	// Dump the root component first, then the actor on top so that on any
	// duplicate key the actor layer wins.
	TSharedRef<FJsonObject> Properties = MakeShared<FJsonObject>();
	if (USceneComponent* Root = Actor->GetRootComponent())
	{
		FJsonObjectConverter::UStructToJsonObject(Root->GetClass(), Root, Properties);
	}
	FJsonObjectConverter::UStructToJsonObject(Actor->GetClass(), Actor, Properties);
	Result->SetObjectField(TEXT("properties"), Properties);

	// Component list (name + reflection type), sorted by name for stable output.
	TArray<TPair<FString, FString>> ComponentList;
	for (const UActorComponent* Component : Actor->GetComponents())
	{
		if (IsValid(Component))
		{
			ComponentList.Add(MakeTuple(Component->GetName(), Component->GetClass()->GetName()));
		}
	}
	ComponentList.Sort([](const TPair<FString, FString>& Lhs, const TPair<FString, FString>& Rhs) { return Lhs.Key < Rhs.Key; });

	TArray<TSharedPtr<FJsonValue>> Components;
	Components.Reserve(ComponentList.Num());
	for (const TPair<FString, FString>& Item : ComponentList)
	{
		TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
		Entry->SetStringField(TEXT("name"), Item.Key);
		Entry->SetStringField(TEXT("type"), Item.Value);
		Components.Add(MakeShared<FJsonValueObject>(Entry));
	}
	Result->SetArrayField(TEXT("components"), Components);
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleDeleteActor(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ActorName;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("name"), ActorName) || ActorName.IsEmpty())
	{
		Result->SetBoolField(TEXT("deleted"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Missing required field: name (get exact names via list_level_actors)"));
		return Result;
	}

	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	ULevel* Level = World != nullptr ? World->GetCurrentLevel() : nullptr;

	AActor* Actor = nullptr;
	if (Level != nullptr)
	{
		for (const TObjectPtr<AActor>& Candidate : Level->Actors)
		{
			if (IsValid(Candidate) && Candidate->GetName() == ActorName)
			{
				Actor = Candidate;
				break;
			}
		}
	}

	if (Actor == nullptr)
	{
		Result->SetBoolField(TEXT("deleted"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No actor named '%s' in the current level"), *ActorName));
		return Result;
	}

	// Official editor path: notifies editor subsystems and participates in undo.
	UEditorActorSubsystem* ActorSubsystem = GEditor->GetEditorSubsystem<UEditorActorSubsystem>();
	const bool bDeleted = ActorSubsystem != nullptr && ActorSubsystem->DestroyActor(Actor);

	Result->SetBoolField(TEXT("deleted"), bDeleted);
	Result->SetStringField(TEXT("name"), ActorName);
	if (!bDeleted)
	{
		Result->SetStringField(TEXT("reason"), TEXT("EditorActorSubsystem::DestroyActor rejected the actor"));
	}
	return Result;
}

// ---------------------------------------------------------------------------
// duplicate_actor
//
// Duplicates one actor in the current level through the same editor subsystem
// path spawn/delete use, so the copy participates in editor notifications and
// undo like a hand-made copy. The engine assigns the copy a fresh name
// (original name plus a numeric suffix); the response reports it so callers
// can address the duplicate without guessing.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleDuplicateActor(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ActorName;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("name"), ActorName) || ActorName.IsEmpty())
	{
		Result->SetBoolField(TEXT("duplicated"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Missing required field: name (get exact names via list_level_actors)"));
		return Result;
	}

	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	ULevel* Level = World != nullptr ? World->GetCurrentLevel() : nullptr;

	AActor* Actor = nullptr;
	if (Level != nullptr)
	{
		for (const TObjectPtr<AActor>& Candidate : Level->Actors)
		{
			if (IsValid(Candidate) && Candidate->GetName() == ActorName)
			{
				Actor = Candidate;
				break;
			}
		}
	}

	if (Actor == nullptr)
	{
		Result->SetBoolField(TEXT("duplicated"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No actor named '%s' in the current level"), *ActorName));
		return Result;
	}

	UEditorActorSubsystem* ActorSubsystem = GEditor->GetEditorSubsystem<UEditorActorSubsystem>();
	// ToWorld=nullptr duplicates into the actor's own world; a zero offset keeps
	// the copy exactly on top of the original, like the editor's Ctrl+W.
	AActor* Duplicate = ActorSubsystem != nullptr ? ActorSubsystem->DuplicateActor(Actor) : nullptr;
	if (Duplicate == nullptr)
	{
		Result->SetBoolField(TEXT("duplicated"), false);
		Result->SetStringField(TEXT("name"), ActorName);
		Result->SetStringField(TEXT("reason"), TEXT("EditorActorSubsystem::DuplicateActor produced no copy"));
		return Result;
	}

	Result->SetBoolField(TEXT("duplicated"), true);
	Result->SetStringField(TEXT("name"), ActorName);
	Result->SetStringField(TEXT("newName"), Duplicate->GetName());
	Result->SetStringField(TEXT("class"), Duplicate->GetClass()->GetName());
	return Result;
}

// Shared lookup for the actor selection / transform commands: resolve one
// current-level actor by exact object name (the same walk delete_actor and
// duplicate_actor perform inline).
static AActor* ForgeMindFindLevelActor(const FString& ActorName)
{
	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	ULevel* Level = World != nullptr ? World->GetCurrentLevel() : nullptr;
	if (Level == nullptr)
	{
		return nullptr;
	}
	for (const TObjectPtr<AActor>& Candidate : Level->Actors)
	{
		if (IsValid(Candidate) && Candidate->GetName() == ActorName)
		{
			return Candidate;
		}
	}
	return nullptr;
}

// Reads the shared [x, y, z] triple shape (location / scale) from the payload.
static bool TryReadVector3(const TSharedPtr<FJsonObject>& Payload, const TCHAR* Field, FVector& OutVector)
{
	const TArray<TSharedPtr<FJsonValue>>* Array = nullptr;
	if (!Payload.IsValid() || !Payload->TryGetArrayField(Field, Array) || Array->Num() < 3)
	{
		return false;
	}
	double X = 0, Y = 0, Z = 0;
	(*Array)[0]->TryGetNumber(X);
	(*Array)[1]->TryGetNumber(Y);
	(*Array)[2]->TryGetNumber(Z);
	OutVector = FVector(X, Y, Z);
	return true;
}

// Reads a rotation triple in the spawn_actor convention: [Pitch, Yaw, Roll] degrees.
static bool TryReadRotator3(const TSharedPtr<FJsonObject>& Payload, const TCHAR* Field, FRotator& OutRotator)
{
	const TArray<TSharedPtr<FJsonValue>>* Array = nullptr;
	if (!Payload.IsValid() || !Payload->TryGetArrayField(Field, Array) || Array->Num() < 3)
	{
		return false;
	}
	double Pitch = 0, Yaw = 0, Roll = 0;
	(*Array)[0]->TryGetNumber(Pitch);
	(*Array)[1]->TryGetNumber(Yaw);
	(*Array)[2]->TryGetNumber(Roll);
	OutRotator = FRotator(Pitch, Yaw, Roll);
	return true;
}

// ---------------------------------------------------------------------------
// get_selected_level_actors
//
// Reports the editor's current actor selection through the official actor
// subsystem. An empty selection is a valid answer (found=true, count=0).
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleGetSelectedLevelActors(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	UEditorActorSubsystem* ActorSubsystem = GEditor != nullptr ? GEditor->GetEditorSubsystem<UEditorActorSubsystem>() : nullptr;
	if (ActorSubsystem == nullptr)
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("The editor actor subsystem is unavailable"));
		return Result;
	}

	TArray<AActor*> Selected = ActorSubsystem->GetSelectedLevelActors();
	TArray<TSharedPtr<FJsonValue>> ActorEntries;
	for (const AActor* Actor : Selected)
	{
		if (Actor == nullptr)
		{
			continue;
		}
		TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
		Entry->SetStringField(TEXT("name"), Actor->GetName());
		Entry->SetStringField(TEXT("class"), Actor->GetClass()->GetName());
		ActorEntries.Add(MakeShared<FJsonValueObject>(Entry));
	}

	Result->SetBoolField(TEXT("found"), true);
	Result->SetNumberField(TEXT("count"), ActorEntries.Num());
	Result->SetField(TEXT("actors"), MakeShared<FJsonValueArray>(ActorEntries));
	return Result;
}

// ---------------------------------------------------------------------------
// set_selected_level_actors
//
// Replaces the editor's actor selection with the named actors. One unresolvable
// name fails the whole command after clearing, so a typo is not half-applied:
// the caller sees set=false and can retry with corrected names.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSetSelectedLevelActors(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	TArray<FString> Names;
	if (Payload.IsValid())
	{
		const TArray<TSharedPtr<FJsonValue>>* NameValues = nullptr;
		if (Payload->TryGetArrayField(TEXT("names"), NameValues) && NameValues != nullptr)
		{
			for (const TSharedPtr<FJsonValue>& Value : *NameValues)
			{
				if (Value.IsValid() && Value->Type == EJson::String)
				{
					Names.Add(Value->AsString());
				}
			}
		}
	}
	if (Names.Num() == 0)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: names (array of actor names)"));
		return Result;
	}

	// Resolve every name BEFORE touching the selection, so a typo leaves the
	// current selection untouched rather than clearing it as a side effect.
	TArray<AActor*> ToSelect;
	for (const FString& Name : Names)
	{
		AActor* Actor = ForgeMindFindLevelActor(Name);
		if (Actor == nullptr)
		{
			Result->SetBoolField(TEXT("set"), false);
			Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No actor named '%s' in the current level"), *Name));
			return Result;
		}
		ToSelect.Add(Actor);
	}

	GEditor->SelectNone(/*bDeselectAll=*/true, /*bNotify=*/true);
	for (AActor* Actor : ToSelect)
	{
		GEditor->SelectActor(Actor, /*bInSelected=*/true, /*bNotify=*/true);
	}

	TArray<TSharedPtr<FJsonValue>> NameValues;
	for (const FString& Name : Names)
	{
		NameValues.Add(MakeShared<FJsonValueString>(Name));
	}
	Result->SetBoolField(TEXT("set"), true);
	Result->SetNumberField(TEXT("count"), ToSelect.Num());
	Result->SetField(TEXT("names"), MakeShared<FJsonValueArray>(NameValues));
	return Result;
}

// ---------------------------------------------------------------------------
// clear_actor_selection
//
// Deselects everything through the editor's own SelectNone, so selection
// subscribers (detail panel, gizmos) are notified exactly like a hand-made
// click into empty space.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleClearActorSelection(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	GEditor->SelectNone(/*bDeselectAll=*/true, /*bNotify=*/true);

	Result->SetBoolField(TEXT("cleared"), true);
	return Result;
}

// ---------------------------------------------------------------------------
// set_actor_transform
//
// Sets an actor's transform in the current level. Fields are optional and
// independent: only the provided location / rotation / scale triples change,
// the rest keeps its current value. Rotation follows the spawn_actor
// convention ([Pitch, Yaw, Roll] degrees). PostEditMove finishes the move the
// same way a gizmo drag does - grid snapping, dirty marking, gizmo refresh.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSetActorTransform(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ActorName;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("name"), ActorName) || ActorName.IsEmpty())
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: name (actor name; location / rotation / scale are optional [x, y, z] triples)"));
		return Result;
	}

	AActor* Actor = ForgeMindFindLevelActor(ActorName);
	if (Actor == nullptr)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No actor named '%s' in the current level"), *ActorName));
		return Result;
	}

	FVector Location;
	FRotator Rotation;
	FVector Scale;
	const bool bLocation = TryReadVector3(Payload, TEXT("location"), Location);
	const bool bRotation = TryReadRotator3(Payload, TEXT("rotation"), Rotation);
	const bool bScale = TryReadVector3(Payload, TEXT("scale"), Scale);
	if (!bLocation && !bRotation && !bScale)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Nothing to set - provide at least one of location / rotation / scale as [x, y, z] triples"));
		return Result;
	}

	FTransform NewTransform = Actor->GetActorTransform();
	if (bLocation)
	{
		NewTransform.SetTranslation(Location);
	}
	if (bRotation)
	{
		NewTransform.SetRotation(Rotation.Quaternion());
	}
	if (bScale)
	{
		NewTransform.SetScale3D(Scale);
	}

	Actor->Modify();
	Actor->SetActorTransform(NewTransform, /*bSweep=*/false, /*OutHit=*/nullptr, ETeleportType::TeleportPhysics);
	Actor->PostEditMove(/*bFinished=*/true);

	Result->SetBoolField(TEXT("set"), true);
	Result->SetStringField(TEXT("name"), ActorName);
	const FTransform Applied = Actor->GetActorTransform();
	TArray<TSharedPtr<FJsonValue>> AppliedLocation;
	AppliedLocation.Add(MakeShared<FJsonValueNumber>(Applied.GetTranslation().X));
	AppliedLocation.Add(MakeShared<FJsonValueNumber>(Applied.GetTranslation().Y));
	AppliedLocation.Add(MakeShared<FJsonValueNumber>(Applied.GetTranslation().Z));
	Result->SetField(TEXT("location"), MakeShared<FJsonValueArray>(AppliedLocation));
	return Result;
}

// ---------------------------------------------------------------------------
// set_component_transform
//
// Sets one scene component's world transform on a named actor. "RootComponent"
// is accepted as the actor's root regardless of the component's actual object
// name, since that is the vocabulary the level designer sees. Optional
// location / rotation / scale triples follow the same rules as
// set_actor_transform.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSetComponentTransform(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ActorName;
	FString ComponentName;
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("name"), ActorName)
			&& !Payload->TryGetStringField(TEXT("actorName"), ActorName)) || ActorName.IsEmpty())
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: name (actor), [component - defaults to RootComponent], location / rotation / scale"));
		return Result;
	}
	Payload->TryGetStringField(TEXT("component"), ComponentName);
	if (ComponentName.IsEmpty())
	{
		ComponentName = TEXT("RootComponent");
	}

	AActor* Actor = ForgeMindFindLevelActor(ActorName);
	if (Actor == nullptr)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No actor named '%s' in the current level"), *ActorName));
		return Result;
	}

	USceneComponent* SceneComponent = nullptr;
	if (ComponentName == TEXT("RootComponent") && Actor->GetRootComponent() != nullptr)
	{
		SceneComponent = Actor->GetRootComponent();
	}
	else
	{
		TArray<UActorComponent*> Components = Actor->GetComponentsByClass(USceneComponent::StaticClass());
		for (UActorComponent* Component : Components)
		{
			if (Component != nullptr && Component->GetName() == ComponentName)
			{
				SceneComponent = Cast<USceneComponent>(Component);
				break;
			}
		}
	}
	if (SceneComponent == nullptr)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No scene component named '%s' on actor '%s'"), *ComponentName, *ActorName));
		return Result;
	}

	FVector Location;
	FRotator Rotation;
	FVector Scale;
	const bool bLocation = TryReadVector3(Payload, TEXT("location"), Location);
	const bool bRotation = TryReadRotator3(Payload, TEXT("rotation"), Rotation);
	const bool bScale = TryReadVector3(Payload, TEXT("scale"), Scale);
	if (!bLocation && !bRotation && !bScale)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Nothing to set - provide at least one of location / rotation / scale as [x, y, z] triples"));
		return Result;
	}

	FTransform NewTransform = SceneComponent->GetComponentTransform();
	if (bLocation)
	{
		NewTransform.SetTranslation(Location);
	}
	if (bRotation)
	{
		NewTransform.SetRotation(Rotation.Quaternion());
	}
	if (bScale)
	{
		NewTransform.SetScale3D(Scale);
	}

	SceneComponent->Modify();
	SceneComponent->SetWorldTransform(NewTransform, /*bSweep=*/false, /*OutHit=*/nullptr, ETeleportType::TeleportPhysics);
	Actor->PostEditMove(/*bFinished=*/true);

	Result->SetBoolField(TEXT("set"), true);
	Result->SetStringField(TEXT("name"), ActorName);
	Result->SetStringField(TEXT("component"), ComponentName);
	return Result;
}

// Reads one class-valued AWorldSettings property (DefaultGameMode etc.) as a
// full object path such as /Game/Tests/BP_Mode.BP_Mode_C; empty when unset.
static FString ForgeMindReadWorldSettingsClass(AWorldSettings* Settings, const TCHAR* FieldName)
{
	FProperty* Prop = Settings->GetClass()->FindPropertyByName(FName(FieldName));
	const FObjectPropertyBase* ObjectProp = CastField<FObjectPropertyBase>(Prop);
	if (ObjectProp == nullptr)
	{
		return FString();
	}
	UObject* Value = ObjectProp->GetObjectPropertyValue(ObjectProp->ContainerPtrToValuePtr<void>(Settings));
	return Value != nullptr ? Value->GetPathName() : FString();
}

// ---------------------------------------------------------------------------
// get_world_settings
//
// Reports the current level's AWorldSettings with the commonly addressed
// class-valued fields as full object paths. found=false means no editor world
// or no settings object, not "empty settings".
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleGetWorldSettings(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	AWorldSettings* Settings = World != nullptr ? World->GetWorldSettings() : nullptr;
	if (Settings == nullptr)
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No editor world settings available"));
		return Result;
	}

	Result->SetBoolField(TEXT("found"), true);
	Result->SetStringField(TEXT("class"), Settings->GetClass()->GetName());
	Result->SetStringField(TEXT("defaultGameMode"), ForgeMindReadWorldSettingsClass(Settings, TEXT("DefaultGameMode")));
	Result->SetStringField(TEXT("defaultPawnClass"), ForgeMindReadWorldSettingsClass(Settings, TEXT("DefaultPawnClass")));
	Result->SetStringField(TEXT("playerControllerClass"), ForgeMindReadWorldSettingsClass(Settings, TEXT("PlayerControllerClass")));
	return Result;
}

// ---------------------------------------------------------------------------
// set_world_settings_property
//
// Writes one reflected AWorldSettings property by name. An empty value is
// refused outright: "clear the field" is not expressible as a value here and
// an empty string would silently import nothing, leaving the caller with a
// success answer and no change (the No. 147 lesson). Class-valued properties
// accept either a /Game asset path (blueprint asset -> its generated class)
// or a reflection class name; everything else goes through ImportText.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSetWorldSettingsProperty(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString Property;
	FString Value;
	if (!Payload.IsValid()
		|| !Payload->TryGetStringField(TEXT("property"), Property) || Property.IsEmpty())
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: property (AWorldSettings property name), value"));
		return Result;
	}
	Payload->TryGetStringField(TEXT("value"), Value);

	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	AWorldSettings* Settings = World != nullptr ? World->GetWorldSettings() : nullptr;
	if (Settings == nullptr)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No editor world settings available"));
		return Result;
	}

	FProperty* Prop = Settings->GetClass()->FindPropertyByName(FName(*Property));
	if (Prop == nullptr)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("AWorldSettings has no property named '%s'"), *Property));
		return Result;
	}
	if (Value.IsEmpty())
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Empty value refused for '%s' - pass a class path, class name or literal"), *Property));
		return Result;
	}

	Settings->Modify();

	if (FObjectPropertyBase* ObjectProp = CastField<FObjectPropertyBase>(Prop))
	{
		UObject* NewValue = nullptr;
		if (Value.StartsWith(TEXT("/Game/")))
		{
			UObject* Asset = ForgeMindBlueprintUtils::ResolveAsset(Value);
			if (const UBlueprint* Blueprint = Cast<UBlueprint>(Asset))
			{
				NewValue = Blueprint->GeneratedClass;
			}
			else if (UClass* AsClass = Cast<UClass>(Asset))
			{
				NewValue = AsClass;
			}
			if (NewValue == nullptr)
			{
				Result->SetBoolField(TEXT("set"), false);
				Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("'%s' resolved to an asset but not to a blueprint or class"), *Value));
				return Result;
			}
		}
		else
		{
			UClass* AsClass = ForgeMindFindFirstObject<UClass>(*Value);
			if (AsClass == nullptr && Value.Len() > 1 && (Value[0] == 'A' || Value[0] == 'U'))
			{
				AsClass = ForgeMindFindFirstObject<UClass>(*Value.RightChop(1));
			}
			if (AsClass == nullptr)
			{
				Result->SetBoolField(TEXT("set"), false);
				Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No UClass named '%s' is loaded (or pass a /Game blueprint asset path)"), *Value));
				return Result;
			}
			NewValue = AsClass;
		}

		if (const FClassProperty* ClassProp = CastField<FClassProperty>(Prop))
		{
			// NewValue is either a generated blueprint class or a reflected
			// UClass; both arrive here typed as UObject.
			UClass* NewClass = Cast<UClass>(NewValue);
			if (NewClass == nullptr || !NewClass->IsChildOf(ClassProp->MetaClass))
			{
				Result->SetBoolField(TEXT("set"), false);
				Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("'%s' is not a %s, which '%s' requires"), *NewValue->GetName(), *ClassProp->MetaClass->GetName(), *Property));
				return Result;
			}
		}

		ObjectProp->SetObjectPropertyValue(ObjectProp->ContainerPtrToValuePtr<void>(Settings), NewValue);
	}
	else if (FStrProperty* StrProp = CastField<FStrProperty>(Prop))
	{
		StrProp->SetPropertyValue(StrProp->ContainerPtrToValuePtr<void>(Settings), Value);
	}
	else
	{
		void* ValuePtr = Prop->ContainerPtrToValuePtr<void>(Settings);
		if (Prop->ImportText(*Value, ValuePtr, /*PortFlags=*/PPF_None, Settings) == nullptr)
		{
			Result->SetBoolField(TEXT("set"), false);
			Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("ImportText failed for '%s' with value '%s'"), *Property, *Value));
			return Result;
		}
	}

	Settings->PostEditChange();
	Settings->MarkPackageDirty();

	Result->SetBoolField(TEXT("set"), true);
	Result->SetStringField(TEXT("property"), Property);
	Result->SetStringField(TEXT("value"), Value);
	return Result;
}

// ---------------------------------------------------------------------------
// automation_list_tests
//
// Enumerates the automation framework's registered tests that are valid to
// run in this editor instance (GetValidTestNames applies the framework's own
// context rules first), then narrows them with the caller's substring filter.
// An empty or missing filter lists everything. An empty match is a valid
// answer (found=true, count=0) - the caller decides what absence means.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleAutomationListTests(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString Filter;
	Payload.IsValid() && Payload->TryGetStringField(TEXT("filter"), Filter);

	TArray<FAutomationTestInfo> TestInfo;
	FAutomationTestFramework::Get().GetValidTestNames(TestInfo);

	TArray<TSharedPtr<FJsonValue>> Entries;
	for (const FAutomationTestInfo& Info : TestInfo)
	{
		// TestName is the framework's registry key (for macro-declared tests the
		// C++ class name) - that is the string StartTestByName accepts, NOT the
		// display path, which is why the two are reported separately.
		const FString& RunName = Info.GetTestName();
		if (!Filter.IsEmpty()
			&& !RunName.Contains(Filter)
			&& !Info.GetDisplayName().Contains(Filter))
		{
			continue;
		}
		TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
		Entry->SetStringField(TEXT("name"), RunName);
		Entry->SetStringField(TEXT("displayName"), Info.GetDisplayName());
		Entries.Add(MakeShared<FJsonValueObject>(Entry));
	}

	Result->SetBoolField(TEXT("found"), true);
	Result->SetNumberField(TEXT("count"), Entries.Num());
	Result->SetField(TEXT("tests"), MakeShared<FJsonValueArray>(Entries));
	if (Entries.Num() == 0)
	{
		Result->SetStringField(TEXT("note"), FString::Printf(TEXT("No registered automation test matches '%s'"), *Filter));
	}
	return Result;
}

// ---------------------------------------------------------------------------
// automation_run_tests
//
// Runs the requested tests on this editor instance through the framework's
// direct entry point. Entries are resolved first: an exact registered name
// runs as-is, anything else is treated as a substring filter and expanded
// against the same list automation_list_tests reports - one unresolvable
// entry fails the whole command rather than running a silent subset.
//
// StartTestByName executes the test body synchronously on the game thread;
// a test that finished cleanly is confirmed with StopTest (which also
// restores the framework's pre-test settings). A test that leaves latent
// commands queued is asynchronous by design and cannot finish inside a
// single synchronous response - its queue is drained and the entry is
// reported as aborted rather than dressed up as a pass.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleAutomationRunTests(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	TArray<FString> Requests;
	if (Payload.IsValid())
	{
		const TArray<TSharedPtr<FJsonValue>>* RequestValues = nullptr;
		if (Payload->TryGetArrayField(TEXT("tests"), RequestValues) && RequestValues != nullptr)
		{
			for (const TSharedPtr<FJsonValue>& Value : *RequestValues)
			{
				if (Value.IsValid() && Value->Type == EJson::String)
				{
					Requests.Add(Value->AsString());
				}
			}
		}
	}
	if (Requests.Num() == 0)
	{
		Result->SetBoolField(TEXT("passed"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: tests (array of registered test names or substring filters)"));
		return Result;
	}

	TArray<FAutomationTestInfo> TestInfo;
	FAutomationTestFramework::Get().GetValidTestNames(TestInfo);

	// Resolve requests before touching the framework: exact registry keys
	// first, then substring expansion over the valid-test list. Matching uses
	// the registry key (TestName) and the display name - NOT the display path,
	// which is not accepted by StartTestByName.
	TArray<FString> Resolved;
	TArray<FString> Unresolved;
	for (const FString& Request : Requests)
	{
		bool bMatched = false;
		for (const FAutomationTestInfo& Info : TestInfo)
		{
			if (Info.GetTestName() == Request)
			{
				Resolved.AddUnique(Info.GetTestName());
				bMatched = true;
			}
		}
		if (bMatched)
		{
			continue;
		}
		for (const FAutomationTestInfo& Info : TestInfo)
		{
			if (Info.GetTestName().Contains(Request)
				|| Info.GetDisplayName().Contains(Request))
			{
				Resolved.AddUnique(Info.GetTestName());
				bMatched = true;
			}
		}
		if (!bMatched)
		{
			Unresolved.Add(Request);
		}
	}
	if (Unresolved.Num() > 0)
	{
		Result->SetBoolField(TEXT("passed"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No registered automation test matches: %s (list candidates via automation_list_tests)"), *FString::Join(Unresolved, TEXT(", "))));
		return Result;
	}
	if (Resolved.Num() == 0)
	{
		Result->SetBoolField(TEXT("passed"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No registered automation test matched the request"));
		return Result;
	}

	FAutomationTestFramework& Framework = FAutomationTestFramework::Get();

	bool bAllPassed = true;
	TArray<TSharedPtr<FJsonValue>> Results;
	for (const FString& TestName : Resolved)
	{
		FAutomationTestExecutionInfo Info;
		Framework.StartTestByName(TestName, /*InRoleIndex=*/0);

		TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
		Entry->SetStringField(TEXT("name"), TestName);

		if (Framework.GetCurrentTest() == nullptr)
		{
			// The framework refused the start. Two distinct refusal branches
			// exist inside StartTestByName; report which one fired instead of
			// merging them into one guess.
			if (!Framework.ContainsTest(TestName))
			{
				Entry->SetBoolField(TEXT("passed"), false);
				Entry->SetStringField(TEXT("status"), TEXT("not_started"));
				Entry->SetStringField(TEXT("reason"), TEXT("The test is not in the framework's registry under that exact name"));
			}
			else if (GIsSlowTask || GIsPlayInEditorWorld)
			{
				Entry->SetBoolField(TEXT("passed"), false);
				Entry->SetStringField(TEXT("status"), TEXT("not_started"));
				Entry->SetStringField(TEXT("reason"), FString::Printf(TEXT("StartTestByName refused the test (GIsSlowTask=%d, GIsPlayInEditorWorld=%d)"), GIsSlowTask ? 1 : 0, GIsPlayInEditorWorld ? 1 : 0));
			}
			else
			{
				Entry->SetBoolField(TEXT("passed"), false);
				Entry->SetStringField(TEXT("status"), TEXT("not_started"));
				Entry->SetStringField(TEXT("reason"), TEXT("StartTestByName returned without starting the test for an unknown reason (check the log)"));
			}
			bAllPassed = false;
			Results.Add(MakeShared<FJsonValueObject>(Entry));
			continue;
		}

		// Drain any leftover latent queue (empty for a synchronous test) and
		// close the run - StopTest computes success from the test body AND any
		// logged errors, then restores the framework's pre-test settings.
		Framework.DequeueAllCommands();
		const bool bSuccess = Framework.StopTest(Info);

		Entry->SetBoolField(TEXT("passed"), bSuccess);
		Entry->SetStringField(TEXT("status"), bSuccess ? TEXT("completed") : TEXT("aborted_or_failed"));
		Entry->SetNumberField(TEXT("errors"), static_cast<double>(Info.GetErrorTotal()));
		Entry->SetNumberField(TEXT("warnings"), static_cast<double>(Info.GetWarningTotal()));
		Entry->SetNumberField(TEXT("durationSeconds"), Info.Duration);
		if (!bSuccess)
		{
			bAllPassed = false;
			TArray<TSharedPtr<FJsonValue>> ErrorValues;
			for (const FAutomationExecutionEntry& EntryLog : Info.GetEntries())
			{
				if (EntryLog.Event.Type == EAutomationEventType::Error)
				{
					ErrorValues.Add(MakeShared<FJsonValueString>(EntryLog.Event.Message));
				}
			}
			Entry->SetField(TEXT("errorMessages"), MakeShared<FJsonValueArray>(ErrorValues));
		}
		Results.Add(MakeShared<FJsonValueObject>(Entry));
	}

	Result->SetBoolField(TEXT("passed"), bAllPassed);
	Result->SetNumberField(TEXT("count"), Results.Num());
	Result->SetField(TEXT("results"), MakeShared<FJsonValueArray>(Results));
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSpawnActor(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ClassName;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("type"), ClassName) || ClassName.IsEmpty())
	{
		Result->SetBoolField(TEXT("spawned"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Missing required field: type (find classes via list_class_hierarchy)"));
		return Result;
	}

	// Reflection names usually drop the C++ 'A' prefix (Actor, PointLight),
	// so tolerate both spellings like the set_pie gameMode lookup does.
	UClass* ActorClass = ForgeMindFindFirstObject<UClass>(*ClassName);
	if (ActorClass == nullptr && ClassName.StartsWith(TEXT("A")))
	{
		ActorClass = ForgeMindFindFirstObject<UClass>(*(ClassName.RightChop(1)));
	}
	if (ActorClass == nullptr || !ActorClass->IsChildOf(AActor::StaticClass()) || ActorClass->HasAnyClassFlags(CLASS_Abstract))
	{
		Result->SetBoolField(TEXT("spawned"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("'%s' is not a spawnable (non-abstract) Actor class"), *ClassName));
		return Result;
	}

	// Read location and rotation from the payload (optional, default to zero).
	FVector SpawnLocation = FVector::ZeroVector;
	FRotator SpawnRotation = FRotator::ZeroRotator;

	const TArray<TSharedPtr<FJsonValue>>* LocArray = nullptr;
	if (Payload->TryGetArrayField(TEXT("location"), LocArray) && LocArray->Num() >= 3)
	{
		double X = 0, Y = 0, Z = 0;
		(*LocArray)[0]->TryGetNumber(X);
		(*LocArray)[1]->TryGetNumber(Y);
		(*LocArray)[2]->TryGetNumber(Z);
		SpawnLocation = FVector(X, Y, Z);
	}

const TArray<TSharedPtr<FJsonValue>>* RotArray = nullptr;
	if (Payload->TryGetArrayField(TEXT("rotation"), RotArray) && RotArray->Num() >= 3)
	{
		double P = 0, Yaw = 0, R = 0;
		(*RotArray)[0]->TryGetNumber(P);   // Pitch
		(*RotArray)[1]->TryGetNumber(Yaw); // Yaw
		(*RotArray)[2]->TryGetNumber(R);   // Roll
		SpawnRotation = FRotator(P, Yaw, R);
	}

	// Optional 'name': rename the spawned actor so later commands (e.g. the
	// level_blueprint levelLiteral node, which matches placed actors by
	// Actor->GetName()) can address it deterministically. If an actor with
	// that name already exists in the current level we reuse it and report
	// spawned=true (idempotent re-runs), instead of stacking duplicates.
	FString RequestedName;
	Payload->TryGetStringField(TEXT("name"), RequestedName);

	if (!RequestedName.IsEmpty())
	{
		UWorld* WorldNow = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
		ULevel* LevelNow = WorldNow != nullptr ? WorldNow->GetCurrentLevel() : nullptr;
		if (LevelNow != nullptr)
		{
			for (const TObjectPtr<AActor>& Candidate : LevelNow->Actors)
			{
				if (IsValid(Candidate) && Candidate->GetName() == RequestedName)
				{
					Result->SetBoolField(TEXT("spawned"), true);
					Result->SetStringField(TEXT("name"), Candidate->GetName());
					Result->SetStringField(TEXT("type"), Candidate->GetClass()->GetName());
					Result->SetBoolField(TEXT("alreadyExists"), true);
					return Result;
				}
			}
		}
	}

	// Official editor path: registers the actor with the current level and
	// notifies editor subsystems; bTransient = false keeps it saveable.
	UEditorActorSubsystem* ActorSubsystem = GEditor->GetEditorSubsystem<UEditorActorSubsystem>();
	AActor* NewActor = ActorSubsystem != nullptr
		? ActorSubsystem->SpawnActorFromClass(ActorClass, SpawnLocation, SpawnRotation)
		: nullptr;

	if (NewActor == nullptr)
	{
		Result->SetBoolField(TEXT("spawned"), false);
		Result->SetStringField(TEXT("reason"), TEXT("EditorActorSubsystem::SpawnActorFromClass returned no actor"));
		return Result;
	}

	if (!RequestedName.IsEmpty())
	{
		// A pending-delete actor can be gone from Level->Actors while its name
		// is still occupied in the outer package. Rename() hard-checks on a
		// duplicate name (Obj.cpp) and crashes the editor, so verify no object
		// with that name exists under the target outer before renaming.
		UObject* Outer = NewActor->GetOuter();
		UObject* NameClash = StaticFindObject(AActor::StaticClass(), Outer, *RequestedName);
		if (NameClash != nullptr && NameClash != NewActor)
		{
			// The requested name is taken by a stale/target object. Do not
			// crash: destroy the just-spawned actor and report it explicitly.
			NewActor->Destroy();
			Result->SetBoolField(TEXT("spawned"), false);
			Result->SetStringField(TEXT("name"), RequestedName);
			Result->SetStringField(TEXT("reason"), FString::Printf(
				TEXT("Actor name '%s' is already occupied in the level"), *RequestedName));
			return Result;
		}
		if (!NewActor->Rename(*RequestedName, Outer,
			REN_DontCreateRedirectors | REN_ForceNoResetLoaders))
		{
			NewActor->Destroy();
			Result->SetBoolField(TEXT("spawned"), false);
			Result->SetStringField(TEXT("name"), RequestedName);
			Result->SetStringField(TEXT("reason"), FString::Printf(
				TEXT("Failed to rename spawned actor to '%s'"), *RequestedName));
			return Result;
		}
	}

	Result->SetBoolField(TEXT("spawned"), true);
	Result->SetStringField(TEXT("name"), NewActor->GetName());
	Result->SetStringField(TEXT("type"), NewActor->GetClass()->GetName());
	return Result;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleSetActorProperty(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ActorName;
	FString PropertyName;
	// 'name' is the canonical actor key; accept 'actor' as an alias because
	// that is the term the command name itself uses and models tend to emit it.
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("name"), ActorName)
			&& !Payload->TryGetStringField(TEXT("actor"), ActorName)) || ActorName.IsEmpty()
		|| !Payload->TryGetStringField(TEXT("property"), PropertyName) || PropertyName.IsEmpty()
		|| !Payload->HasField(TEXT("value")))
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: name (the actor name from list_level_actors), property, value (property names via get_actor_details)"));
		return Result;
	}

	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	ULevel* Level = World != nullptr ? World->GetCurrentLevel() : nullptr;

	AActor* Actor = nullptr;
	if (Level != nullptr)
	{
		for (const TObjectPtr<AActor>& Candidate : Level->Actors)
		{
			if (IsValid(Candidate) && Candidate->GetName() == ActorName)
			{
				Actor = Candidate;
				break;
			}
		}
	}

	if (Actor == nullptr)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No actor named '%s' in the current level"), *ActorName));
		return Result;
	}

	// Same merge scope as get_actor_details: actor layer first, root component
	// as fallback - so any property the details dump shows is settable here.
	UObject* Owner = Actor;
	FProperty* Property = FindFProperty<FProperty>(Actor->GetClass(), *PropertyName);
	if (Property == nullptr)
	{
		if (USceneComponent* Root = Actor->GetRootComponent())
		{
			Property = FindFProperty<FProperty>(Root->GetClass(), *PropertyName);
			Owner = Root;
		}
	}
	if (Property == nullptr)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Property '%s' not found on actor '%s' or its root component"), *PropertyName, *ActorName));
		return Result;
	}

	const TSharedPtr<FJsonValue> JsonValue = Payload->TryGetField(TEXT("value"));
	if (!JsonValue.IsValid())
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Missing required field: value"));
		return Result;
	}

	void* ValueData = Property->ContainerPtrToValuePtr<void>(Owner);
	bool bImported = false;

	// FText properties get a dedicated conversion: the host only passes the
	// describing information (source text / namespace / key / string table /
	// format arguments) and the full FText - including its localization
	// identity - is assembled here. ImportText_Direct would only ever produce
	// identity-less literals, so it is bypassed for text properties.
	if (FTextProperty* TextProperty = CastField<FTextProperty>(Property))
	{
		FText NewText;
		FString TextError;
		if (!TryBuildTextFromJson(JsonValue, NewText, TextError))
		{
			Result->SetBoolField(TEXT("set"), false);
			Result->SetStringField(TEXT("reason"), TextError);
			return Result;
		}
		TextProperty->SetPropertyValue(ValueData, NewText);
		bImported = true;
	}
	else if (JsonValue->Type == EJson::Object || JsonValue->Type == EJson::Array)
	{
		// Struct/container properties don't accept JSON through ImportText, so
		// write them via the JsonUtilities converter instead.
		bImported = FJsonObjectConverter::JsonValueToUProperty(JsonValue, Property, ValueData);
	}
	else
	{
		// Scalar values go through the property text import path so that
		// strings get full property parsing. Object properties accept both a
		// bare object path (/Game/Props/SM_Chair.SM_Chair) and the exported
		// wrapper form (/Script/Engine.StaticMesh'/Game/.../SM_Chair...');
		// unloaded assets are resolved/loaded by the import machinery.
		FString ImportText;
		if (JsonValue->Type == EJson::String)
		{
			ImportText = JsonValue->AsString();
		}
		else if (JsonValue->Type == EJson::Number)
		{
			ImportText = FString::SanitizeFloat(JsonValue->AsNumber());
		}
		else if (JsonValue->Type == EJson::Boolean)
		{
			ImportText = JsonValue->AsBool() ? TEXT("true") : TEXT("false");
		}
		else
		{
			Result->SetBoolField(TEXT("set"), false);
			Result->SetStringField(TEXT("reason"), TEXT("Unsupported JSON value type for property import"));
			return Result;
		}

		const TCHAR* TextPtr = *ImportText;
		bImported = Property->ImportText(TextPtr, ValueData, PPF_PropertyWindow, Owner) != nullptr;

		if (!bImported && CastField<FObjectPropertyBase>(Property) != nullptr)
		{
			// Give asset references a clearer diagnosis than the generic
			// "cannot be assigned" - the usual culprits are a bad path, a
			// missing asset or a class that does not match the property.
			Result->SetBoolField(TEXT("set"), false);
			Result->SetStringField(TEXT("reason"), FString::Printf(
				TEXT("Object reference '%s' could not be resolved for property '%s' - check the asset path (%s) exists and its class matches"),
				*ImportText, *PropertyName, *CastField<FObjectPropertyBase>(Property)->PropertyClass->GetName()));
			return Result;
		}
	}

	if (!bImported)
	{
		Result->SetBoolField(TEXT("set"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Value cannot be assigned to property '%s'"), *PropertyName));
		return Result;
	}

	// Editor-visible change: refresh details panel and feed the undo buffer.
	FPropertyChangedEvent ChangedEvent(Property);
	Owner->PreEditChange(Property);
	Owner->PostEditChangeProperty(ChangedEvent);

	Result->SetBoolField(TEXT("set"), true);
	Result->SetStringField(TEXT("name"), ActorName);
	Result->SetStringField(TEXT("property"), PropertyName);
	Result->SetStringField(TEXT("layer"), Owner == Actor ? TEXT("actor") : TEXT("rootComponent"));
	return Result;
}

UClass* ForgeMindResolveBlueprintClassByName(const FString& BlueprintName)
{
	// Blueprint generated class name is BlueprintName + "_C"; sibling blueprints in the same group may not be loaded into memory yet.
	if (UClass* Generated = ForgeMindFindFirstObject<UClass>(*(BlueprintName + TEXT("_C"))))
	{
		return Generated;
	}
	// Full asset path (e.g. /Game/Tests/UE5_0/Inherit_Base_B from [Extends] after cross-block
	// alias injection): load directly, do not prepend a root directory — that produced
	// "/Game/Tests//Game/Tests/..." double-slash package names and a Fatal at
	// UObjectGlobals.cpp:614 (2026-10-08, Inherit_Child_B crash).
	if (BlueprintName.StartsWith(TEXT("/")))
	{
		FString BpAssetPath = BlueprintName;
		if (!BpAssetPath.Contains(TEXT(".")))
		{
			BpAssetPath = FString::Printf(TEXT("%s.%s"), *BlueprintName, *FPaths::GetBaseFilename(BlueprintName));
		}
		if (UBlueprint* Bp = LoadObject<UBlueprint>(nullptr, *BpAssetPath))
		{
			if (Bp->GeneratedClass != nullptr)
			{
				return Bp->GeneratedClass;
			}
		}
		return nullptr;
	}
	// If still not found, load by known asset root directory and get its GeneratedClass.
	for (const FString& Root : { FString(TEXT("/Game/Tests")), FString(TEXT("/Game")) })
	{
		const FString BpAssetPath = FString::Printf(TEXT("%s/%s.%s"), *Root, *BlueprintName, *BlueprintName);
		if (UBlueprint* Bp = LoadObject<UBlueprint>(nullptr, *BpAssetPath))
		{
			if (Bp->GeneratedClass != nullptr)
			{
				return Bp->GeneratedClass;
			}
		}
	}
	return nullptr;
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleCreateBlueprint(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ClassName;
	FString AssetPath;
	// 'path' is the canonical asset key; accept 'assetPath' as an alias since
	// the tool's own top-level 'path' carries the .uproject instead.
	if (!Payload.IsValid()
		|| !Payload->TryGetStringField(TEXT("parentClass"), ClassName) || ClassName.IsEmpty()
		|| (!Payload->TryGetStringField(TEXT("path"), AssetPath)
			&& !Payload->TryGetStringField(TEXT("assetPath"), AssetPath)) || AssetPath.IsEmpty())
	{
		Result->SetBoolField(TEXT("created"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: parentClass (reflection class name, e.g. Actor), path (project asset path, e.g. /Game/Blueprints/BP_Thing)"));
		return Result;
	}

	// A Blueprint Macro Library is a UBlueprint asset whose parent class is
	// UBlueprintFunctionLibrary and whose BlueprintType is BPTYPE_MacroLibrary.
	// It has no dedicated C++ class, so "BlueprintMacroLibrary" is an asset-type
	// alias rather than a reflectable class name. Resolve it to the function
	// library base class and flag it for BPTYPE_MacroLibrary below.
	const bool bIsMacroLibrary = ClassName.Equals(TEXT("BlueprintMacroLibrary"), ESearchCase::IgnoreCase);

	// Same resolution rules as list_class_hierarchy: reflection classes carry
		// no namespace, tolerate the C++ type prefix (AActor -> Actor).
		UClass* ParentClass = ForgeMindFindFirstObject<UClass>(*ClassName);
		if (ParentClass == nullptr && ClassName.Len() > 1 && (ClassName[0] == 'U' || ClassName[0] == 'A' || ClassName[0] == 'F'))
		{
			ParentClass = ForgeMindFindFirstObject<UClass>(*ClassName.RightChop(1));
		}
		// Blueprint class (e.g. [Extends(typeof(BP_Base))]): named resolution generates class (_C suffix +
		// asset root directory load). Linked to the class field of add_blueprint_node.
		if (ParentClass == nullptr)
		{
			ParentClass = ForgeMindResolveBlueprintClassByName(ClassName);
		}
		if (ParentClass == nullptr)
	{
		if (bIsMacroLibrary)
		{
			ParentClass = UBlueprintFunctionLibrary::StaticClass();
		}
		else
		{
			Result->SetBoolField(TEXT("created"), false);
			Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No UClass named '%s' is loaded (valid names via list_class_hierarchy)"), *ClassName));
			return Result;
		}
	}
	// A Blueprint Function Library is a UBlueprint whose parent is the abstract
	// UBlueprintFunctionLibrary base. The editor's own "New Blueprint Function
	// Library" action creates exactly that, bypassing CanCreateBlueprintOfClass
	// (that gate only filters the parent-class picker dialog and refuses abstract
	// classes). Permit it explicitly so create_blueprint can build function
	// libraries from the MCP/DSL side.
	const bool bIsFunctionLibrary = ParentClass->IsChildOf(UBlueprintFunctionLibrary::StaticClass());
	if (!bIsFunctionLibrary && !FKismetEditorUtilities::CanCreateBlueprintOfClass(ParentClass))
	{
		Result->SetBoolField(TEXT("created"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Class '%s' cannot be used as a blueprint parent"), *ParentClass->GetName()));
		return Result;
	}

	// Path normalisation + clobber check: single entry point shared by every
	// create_* asset command (see PrepareNewAssetLocation).
	FString PackagePath;
	FString AssetName;
	FString PathReason;
	if (!ForgeMindBlueprintUtils::PrepareNewAssetLocation(AssetPath, TEXT("/Game/Blueprints/BP_Thing"),
		PackagePath, AssetName, PathReason))
	{
		Result->SetBoolField(TEXT("created"), false);
		Result->SetStringField(TEXT("reason"), PathReason);
		return Result;
	}

	// Guard against stale in-memory packages: a previous creation attempt
	// that crashed or a failed deletion can leave a UPackage in memory that
	// AssetRegistry (disk-only check above) doesn't see. CreateBlueprint
	// asserts if FindObject<UBlueprint>(Outer, Name) finds a remnant.
	UPackage* Package = nullptr;
	if (UPackage* StalePackage = FindObject<UPackage>(nullptr, *PackagePath))
	{
		// Check if the package actually contains a blueprint
		if (UBlueprint* StaleBP = FindObject<UBlueprint>(StalePackage, *AssetName))
		{
// Close any open asset editor for this blueprint, the editor
				// subsystem holds a strong reference that prevents GC.
			if (GEditor)
			{
				UAssetEditorSubsystem* AssetEditorSys = GEditor->GetEditorSubsystem<UAssetEditorSubsystem>();
				if (AssetEditorSys)
				{
					AssetEditorSys->CloseAllEditorsForAsset(StaleBP);
				}
			}

			// Mark the stale blueprint AND its generated classes as garbage.
			// A UBlueprint has child UBlueprintGeneratedClass objects that
			// also need to be marked, otherwise they keep the package alive.
			StaleBP->MarkAsGarbage();
			if (UClass* GenClass = StaleBP->GeneratedClass)
			{
				GenClass->MarkAsGarbage();
			}
			if (UClass* SkeletonClass = StaleBP->ParentClass)
			{
				// Skeleton generated class may also hold references
			}
			// Also clear the package's link to the blueprint so the
			// subsequent FindObject in CreateBlueprint won't find it.
			StalePackage->MarkAsGarbage();
			// Force a garbage collection pass to clear the stale objects.
			CollectGarbage(GARBAGE_COLLECTION_KEEPFLAGS, true);
		}
		// Re-check: if the stale blueprint is gone after GC, create a fresh package
		if (FindObject<UBlueprint>(nullptr, *FString::Printf(TEXT("%s.%s"), *PackagePath, *AssetName)))
		{
			// Still there, try renaming it out of the way so a fresh
			// package can be created. This is the nuclear option: we
			// rename the stale object to a unique temporary name, then
			// let GC eventually collect it.
			if (UBlueprint* StillStaleBP = FindObject<UBlueprint>(nullptr, *FString::Printf(TEXT("%s.%s"), *PackagePath, *AssetName)))
			{
				const FString TempName = FString::Printf(TEXT("Stale_%s_%s"), *AssetName, *FGuid::NewGuid().ToString(EGuidFormats::Digits));
				StillStaleBP->Rename(*TempName, StalePackage, REN_DontCreateRedirectors | REN_ForceNoResetLoaders);
				StillStaleBP->MarkAsGarbage();
				CollectGarbage(GARBAGE_COLLECTION_KEEPFLAGS, true);
			}
			// Final check
			if (FindObject<UBlueprint>(nullptr, *FString::Printf(TEXT("%s.%s"), *PackagePath, *AssetName)))
			{
				// Still there, refuse rather than crash
				Result->SetBoolField(TEXT("created"), false);
				Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("A stale blueprint '%s' exists in memory but not on disk. Clear the editor's transient data or restart the editor."), *PackagePath));
				return Result;
			}
		}
		// The stale object is gone, create a fresh package
		Package = CreatePackage(*PackagePath);
	}
	else
	{
		Package = CreatePackage(*PackagePath);
	}

	// When the parent class is UUserWidget (or a subclass of it), the asset
	// must be created as a UWidgetBlueprint with a UWidgetBlueprintGeneratedClass
	// so the editor opens the Widget Blueprint designer (with its hierarchy
	// panel, palette, and default root Canvas Panel) instead of a bare event
	// graph.  Using UBlueprint for a UserWidget parent produces a broken asset
	// that has no designer tab and cannot hold widget child slots.
	UClass* BlueprintClass = UBlueprint::StaticClass();
	UClass* GeneratedClass = UBlueprintGeneratedClass::StaticClass();
	if (ParentClass->IsChildOf(UUserWidget::StaticClass()))
	{
		BlueprintClass = UWidgetBlueprint::StaticClass();
		GeneratedClass = UWidgetBlueprintGeneratedClass::StaticClass();
	}

	// Argument order follows the engine's own usage (Kismet2.cpp): blueprint
	// class first, generated class second - swapping them feeds nullptr into
	// the TSubclassOf conversion and crashes NewObject with a null class.
	// BlueprintType must match the editor's factory (EditorFactories.cpp:6972):
	// BPTYPE_FunctionLibrary for UBlueprintFunctionLibrary parents, else
	// BPTYPE_Normal. Using BPTYPE_Normal for a function library breaks
	// __WorldContext handling — IsStaticFunctionGraph (EdGraphSchema_K2.cpp:5678)
	// checks BlueprintType first, and bIsStaticFunction
	// (BlueprintCompilationManager.cpp:2866) gates both __WorldContext
	// injection and MD_WorldContext metadata; a mismatch between the entry
	// node's FUNC_Static-driven __WorldContext pin and the missing metadata
	// causes "Could not find a pin for the parameter __WorldContext" on load.
		// BPTYPE_MacroLibrary for blueprint macro libraries (their macros expand
	// inline at call sites via tunnel nodes). BPTYPE_FunctionLibrary for ordinary
	// static function libraries. BPTYPE_Normal otherwise.
	const EBlueprintType BPType = bIsMacroLibrary ? BPTYPE_MacroLibrary : (bIsFunctionLibrary ? BPTYPE_FunctionLibrary : BPTYPE_Normal);
	UBlueprint* Blueprint = FKismetEditorUtilities::CreateBlueprint(
		ParentClass, Package, FName(*AssetName), BPType,
		BlueprintClass, GeneratedClass);
	if (Blueprint == nullptr)
	{
		Result->SetBoolField(TEXT("created"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Blueprint creation failed for parent '%s' at '%s'"), *ParentClass->GetName(), *PackagePath));
		return Result;
	}

	// Make it immediately usable and visible, then mark it modified and keep
	// it dirty: the dirty flag is what drives the editor's persistence - it
	// shows the modified marker in the content browser and triggers the save
	// prompt on close, which is what actually writes the .uasset to disk.
	// Without it nothing gets persisted.
	FKismetEditorUtilities::CompileBlueprint(Blueprint);
	FAssetRegistryModule::AssetCreated(Blueprint);
	Blueprint->MarkPackageDirty();

	// Optional 'replicates' (class-level [Replicates]): set bReplicates on the Actor
	// CDO so instances replicate by default (equivalent to the editor's "Replicates"
	// checkbox under Actor). Must run after the compile above so GeneratedClass/CDO
	// exist; non-Actor parents ignore it.
	bool bWantsReplicates = false;
	if (Payload->TryGetBoolField(TEXT("replicates"), bWantsReplicates) && bWantsReplicates
		&& Blueprint->GeneratedClass != nullptr)
	{
		if (AActor* ActorCDO = Cast<AActor>(Blueprint->GeneratedClass->GetDefaultObject()))
		{
			// bReplicates is a protected UPROPERTY (bitfield) on AActor; write it through
			// the property system to bypass C++ access control (the editor's "Replicates"
			// checkbox edits the same reflected property).
			if (FBoolProperty* ReplicatesProp = FindFProperty<FBoolProperty>(ActorCDO->GetClass(), TEXT("bReplicates")))
			{
				ReplicatesProp->SetPropertyValue_InContainer(ActorCDO, true);
				Blueprint->MarkPackageDirty();
			}
		}
	}

	// Optional 'implements' field: array of interface asset paths to implement.
	// FBlueprintEditorUtils::ImplementNewInterface attaches the interface and
	// auto-builds an implementation function graph for each interface message
	// (signature only — the caller fills in the body via list_blueprint_graph
	// + add_blueprint_node, since create_function_graph would collide with
	// the auto-built graph).
	const TArray<TSharedPtr<FJsonValue>>* ImplementsArray = nullptr;
	if (Payload->TryGetArrayField(TEXT("implements"), ImplementsArray) && ImplementsArray != nullptr && ImplementsArray->Num() > 0)
	{
		for (const TSharedPtr<FJsonValue>& ImplVal : *ImplementsArray)
		{
			FString InterfacePath;
			if (!ImplVal.IsValid() || !ImplVal->TryGetString(InterfacePath) || InterfacePath.IsEmpty())
			{
				continue;
			}
			UBlueprint* InterfaceBP = ForgeMindBlueprintUtils::ResolveBlueprint(InterfacePath);
			FName InterfaceName = NAME_None;
			if (InterfaceBP != nullptr && InterfaceBP->GeneratedClass != nullptr)
			{
				InterfaceName = InterfaceBP->GeneratedClass->GetFName();
			}
			else
			{
				// Native engine interfaces (e.g. UserListEntry, required by UListView) have no
				// blueprint asset to resolve. ImplementNewInterface takes the UClass name either
				// way, so accept a native interface class by name as well.
				UClass* NativeInterface = ForgeMindFindFirstObject<UClass>(*InterfacePath);
				if (NativeInterface == nullptr && !InterfacePath.StartsWith(TEXT("U")))
					NativeInterface = ForgeMindFindFirstObject<UClass>(*FString::Printf(TEXT("U%s"), *InterfacePath));
				if (NativeInterface != nullptr && NativeInterface->IsChildOf(UInterface::StaticClass()))
					InterfaceName = NativeInterface->GetFName();
			}
			if (InterfaceName == NAME_None)
			{
				Result->SetBoolField(TEXT("created"), false);
				Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("implements: no interface blueprint or native interface found at '%s'"), *InterfacePath));
				return Result;
			}
			FBlueprintEditorUtils::ImplementNewInterface(Blueprint, InterfaceName);

			// ImplementNewInterface skips void interface functions: its condition
			// CanKismetOverrideFunction && !FunctionCanBePlacedAsEvent is false for
			// void + FUNC_BlueprintEvent (FunctionCanBePlacedAsEvent returns true
			// when there are no output params). UE expects those to be implemented
			// via event nodes, but the test expects a function graph with
			// entry/result nodes. Manually create implementation graphs for the
			// skipped (void) functions, mirroring ImplementNewInterface's own path
			// (CreateNewGraph + AddInterfaceGraph) and registering them on the
			// FBPInterfaceDescription so list_blueprint_graph discovers them.
			UClass* InterfaceClass = InterfaceBP != nullptr ? InterfaceBP->GeneratedClass : nullptr;
			if (InterfaceClass == nullptr)
			{
				// Native interface path: resolve by the name ImplementNewInterface just accepted.
				for (TObjectIterator<UClass> It; It; ++It)
				{
					if (It->GetFName() == InterfaceName && It->IsChildOf(UInterface::StaticClass()))
					{
						InterfaceClass = *It;
						break;
					}
				}
			}
			UE_LOG(LogForgeMindBridge, Warning, TEXT("implements: InterfaceClass=%s, ImplementedInterfaces.Num=%d"), InterfaceClass != nullptr ? *InterfaceClass->GetName() : TEXT("null"), Blueprint->ImplementedInterfaces.Num());
			FBPInterfaceDescription* ImplDesc = nullptr;
			for (FBPInterfaceDescription& Desc : Blueprint->ImplementedInterfaces)
			{
				UE_LOG(LogForgeMindBridge, Warning, TEXT("implements: Desc.Interface=%s"), Desc.Interface != nullptr ? *Desc.Interface->GetName() : TEXT("null"));
				if (Desc.Interface == InterfaceClass)
				{
					ImplDesc = &Desc;
					break;
				}
			}
			UE_LOG(LogForgeMindBridge, Warning, TEXT("implements: ImplDesc=%s"), ImplDesc != nullptr ? TEXT("found") : TEXT("null"));
			for (TFieldIterator<UFunction> FuncIt(InterfaceClass, EFieldIteratorFlags::IncludeSuper); FuncIt; ++FuncIt)
			{
				UFunction* InterfaceFunc = *FuncIt;
				const bool bCanOverride = UEdGraphSchema_K2::CanKismetOverrideFunction(InterfaceFunc);
				UE_LOG(LogForgeMindBridge, Warning, TEXT("implements: Func=%s, CanOverride=%d, Flags=0x%X"), *InterfaceFunc->GetName(), bCanOverride ? 1 : 0, InterfaceFunc->FunctionFlags);
				if (!bCanOverride)
				{
					continue;
				}
				const FName FuncName = InterfaceFunc->GetFName();
				UEdGraph* ExistingGraph = FindObject<UEdGraph>(Blueprint, *FuncName.ToString());
				UE_LOG(LogForgeMindBridge, Warning, TEXT("implements: ExistingGraph=%s"), ExistingGraph != nullptr ? TEXT("exists") : TEXT("null"));
				if (ExistingGraph != nullptr)
				{
					continue;
				}
				UEdGraph* NewImplGraph = FBlueprintEditorUtils::CreateNewGraph(
					Blueprint, FuncName, UEdGraph::StaticClass(), UEdGraphSchema_K2::StaticClass());
				NewImplGraph->bAllowDeletion = false;
				// Mirror ImplementNewInterface (BlueprintEditorUtils.cpp L6488): bind the
				// graph to the interface function so the compiler treats it as that
				// message's implementation rather than an unrelated same-named graph.
				NewImplGraph->InterfaceGuid = FBlueprintEditorUtils::FindInterfaceFunctionGuid(InterfaceFunc, InterfaceClass);
				FBlueprintEditorUtils::AddInterfaceGraph(Blueprint, NewImplGraph, InterfaceClass);
				// AddInterfaceGraph (CreateFunctionGraphTerminators) only creates a
				// result node when the function has out params. void interface
				// functions get an entry but no result, while the test expects both
				// (FindTerminators looks for K2Node_FunctionResult). Create it manually.
				bool bHasResult = false;
				UK2Node_FunctionEntry* EntryNode = nullptr;
				for (UEdGraphNode* Node : NewImplGraph->Nodes)
				{
					if (Cast<UK2Node_FunctionResult>(Node) != nullptr) bHasResult = true;
					if (EntryNode == nullptr) EntryNode = Cast<UK2Node_FunctionEntry>(Node);
				}
				if (!bHasResult)
				{
					UK2Node_FunctionResult* ResultNode = NewObject<UK2Node_FunctionResult>(NewImplGraph);
					ResultNode->CreateNewGuid();
					ResultNode->PostPlacedNewNode();
					if (EntryNode != nullptr)
					{
						ResultNode->FunctionReference = EntryNode->FunctionReference;
					}
					ResultNode->SetFlags(RF_Transactional);
					ResultNode->AllocateDefaultPins();
					NewImplGraph->AddNode(ResultNode);
				}
				if (ImplDesc != nullptr)
				{
					ImplDesc->Graphs.Add(NewImplGraph);
				}
				// NOTE: deliberately NOT added to Blueprint->FunctionGraphs.
				// ImplementNewInterface (BlueprintEditorUtils.cpp L6490-6492) registers an
				// implementation graph on the FBPInterfaceDescription only; adding it to
				// FunctionGraphs as well makes the compiler see the same graph twice and
				// fail with "found multiple functions with the same name <X>", which also
				// shows up in the editor as the message appearing both under Interfaces and
				// under Functions. Lookups reach it through CollectTargetableGraphs.
				UE_LOG(LogForgeMindBridge, Warning, TEXT("implements: created graph %s, nodes=%d"), *FuncName.ToString(), NewImplGraph->Nodes.Num());
			}
		}
		// Re-compile so the new interface graphs are baked into the class.
		FKismetEditorUtilities::CompileBlueprint(Blueprint);
		Blueprint->MarkPackageDirty();
	}

	Result->SetBoolField(TEXT("created"), true);
	Result->SetBoolField(TEXT("dirty"), Blueprint->GetPackage()->IsDirty());
	Result->SetStringField(TEXT("path"), FString::Printf(TEXT("%s.%s"), *PackagePath, *AssetName));
	Result->SetStringField(TEXT("parentClass"), ParentClass->GetName());
	return Result;
}

// ---------------------------------------------------------------------------
// list_editor_settings
//
// Enumerates all UDeveloperSettings subclasses whose GetCategoryName()
// matches the requested category (case-insensitive substring). For each
// matching class, lists every UPROPERTY whose name contains "color" (case-
// insensitive) along with its current value as "#RRGGBB" hex. If no
// category filter is supplied, all UDeveloperSettings subclasses are
// returned.
//
// Payload keys (all optional):
//   category   - case-insensitive substring to filter by
//                (e.g. "Content Editors", "General", "Plugins")
//   colorsOnly - if true (default), only properties containing "color" are
//                listed; if false, all properties are listed
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleListEditorSettings(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString CategoryFilter;
	const bool bHasCategory = Payload.IsValid() && Payload->TryGetStringField(TEXT("category"), CategoryFilter);
	bool bColorsOnly = true;
	if (Payload.IsValid())
	{
		bool bColorsOnlyValue = false;
		if (Payload->TryGetBoolField(TEXT("colorsOnly"), bColorsOnlyValue))
		{
			bColorsOnly = bColorsOnlyValue;
		}
	}

	TArray<TSharedPtr<FJsonValue>> SettingsArray;

	// Iterate over every loaded UClass and collect UDeveloperSettings
	// subclasses. TObjectIterator<UClass> walks all registered class
	// objects in the current process.
	for (TObjectIterator<UClass> ClassIt; ClassIt; ++ClassIt)
	{
		UClass* Class = *ClassIt;
		if (Class == nullptr)
		{
			continue;
		}
		if (!Class->IsChildOf(UDeveloperSettings::StaticClass()))
		{
			continue;
		}
		if (Class == UDeveloperSettings::StaticClass())
		{
			continue; // skip the base class itself
		}

		// Retrieve the category name through the CDO's virtual function.
		const UDeveloperSettings* CDO = Cast<UDeveloperSettings>(Class->GetDefaultObject(/*bNative*/ false));
		if (CDO == nullptr)
		{
			continue;
		}

		const FString CategoryName = CDO->GetCategoryName().ToString();
		const FString SectionName = CDO->GetSectionName().ToString();

		// Apply category filter (case-insensitive substring match).
		if (bHasCategory && !CategoryName.Contains(CategoryFilter, ESearchCase::IgnoreCase))
		{
			continue;
		}

		// Use the class metadata DisplayName if available.
		FString DisplayName = Class->GetName();
		if (Class->HasMetaData(TEXT("DisplayName")))
		{
			DisplayName = Class->GetMetaData(TEXT("DisplayName"));
		}

		TSharedPtr<FJsonObject> Entry = MakeShared<FJsonObject>();
		Entry->SetStringField(TEXT("className"), Class->GetName());
		Entry->SetStringField(TEXT("category"), CategoryName);
		Entry->SetStringField(TEXT("section"), SectionName);
		Entry->SetStringField(TEXT("displayName"), DisplayName);

		// Walk all UPROPERTY fields and collect those whose name contains
		// "color" (when bColorsOnly is true) or all of them.
		TArray<TSharedPtr<FJsonValue>> PropsArray;
		for (TFieldIterator<FProperty> PropIt(Class); PropIt; ++PropIt)
		{
			FProperty* Prop = *PropIt;
			if (Prop == nullptr)
			{
				continue;
			}

			const FString PropName = Prop->GetName();
			if (bColorsOnly && !PropName.Contains(TEXT("Color"), ESearchCase::IgnoreCase))
			{
				continue;
			}

			TSharedPtr<FJsonObject> PropEntry = MakeShared<FJsonObject>();
			PropEntry->SetStringField(TEXT("name"), PropName);
			PropEntry->SetStringField(TEXT("type"), Prop->GetClass()->GetName());

			// For FColor / FLinearColor properties, extract the current
			// value from the CDO and format it as "#RRGGBB".
			const void* ValuePtr = Prop->ContainerPtrToValuePtr<void>(CDO);
			if (FStructProperty* StructProp = CastField<FStructProperty>(Prop))
			{
				if (StructProp->Struct == TBaseStructure<FColor>::Get())
				{
					const FColor* Color = static_cast<const FColor*>(ValuePtr);
					PropEntry->SetStringField(TEXT("value"),
						FString::Printf(TEXT("#%02X%02X%02X"), Color->R, Color->G, Color->B));
				}
				else if (StructProp->Struct == TBaseStructure<FLinearColor>::Get())
				{
					const FLinearColor* LinearColor = static_cast<const FLinearColor*>(ValuePtr);
					const FColor Color = LinearColor->ToFColor(true);
					PropEntry->SetStringField(TEXT("value"),
						FString::Printf(TEXT("#%02X%02X%02X"), Color.R, Color.G, Color.B));
				}
			}

			PropsArray.Add(MakeShared<FJsonValueObject>(PropEntry));
		}
		Entry->SetArrayField(TEXT("properties"), PropsArray);
		SettingsArray.Add(MakeShared<FJsonValueObject>(Entry));
	}

	Result->SetBoolField(TEXT("success"), true);
	Result->SetArrayField(TEXT("settings"), SettingsArray);
	Result->SetNumberField(TEXT("count"), SettingsArray.Num());
	return Result;
}
// ---------------------------------------------------------------------------
// HandleAddActionMapping
//
// Registers an action-to-key mapping in the project Input Settings so that
// K2Node_InputActionEvent nodes referencing this action name can bind at
// runtime.  The bridge validates action name registration before creating
// InputAction event nodes (ForgeMindBridgeClient_BlueprintGraph.cpp), so
// this handler must be called before add_blueprint_node with kind=inputaction.
//
// Payload keys:
//   action - the action name (FName, e.g. "Jump")
//   key    - the key name (e.g. "SpaceBar", "W")
//   shift  - optional modifier (default false)
//   ctrl   - optional modifier (default false)
//   alt    - optional modifier (default false)
//   cmd    - optional modifier (default false)
//
// Idempotent: if an identical mapping already exists, returns added=true
// with alreadyExists=true so test re-runs do not duplicate entries.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleAddActionMapping(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString ActionName;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("action"), ActionName) || ActionName.IsEmpty())
	{
		Result->SetBoolField(TEXT("added"), false);
		Result->SetStringField(TEXT("reason"), TEXT("missing or empty 'action' field"));
		return Result;
	}

	FString KeyName;
	if (!Payload->TryGetStringField(TEXT("key"), KeyName) || KeyName.IsEmpty())
	{
		Result->SetBoolField(TEXT("added"), false);
		Result->SetStringField(TEXT("reason"), TEXT("missing or empty 'key' field"));
		return Result;
	}

	bool bShift = false, bCtrl = false, bAlt = false, bCmd = false;
	Payload->TryGetBoolField(TEXT("shift"), bShift);
	Payload->TryGetBoolField(TEXT("ctrl"), bCtrl);
	Payload->TryGetBoolField(TEXT("alt"), bAlt);
	Payload->TryGetBoolField(TEXT("cmd"), bCmd);

	// Build FKey from the key name.  FKey uses FName internally; common keys
	// like "SpaceBar", "W", "A", "D" are registered by the engine at startup.
	const FKey Key(*KeyName);
	if (!Key.IsValid())
	{
		Result->SetBoolField(TEXT("added"), false);
		Result->SetStringField(TEXT("reason"),
			FString::Printf(TEXT("unknown key '%s'"), *KeyName));
		return Result;
	}

	UInputSettings* InputSettings = GetMutableDefault<UInputSettings>();
	if (InputSettings == nullptr)
	{
		Result->SetBoolField(TEXT("added"), false);
		Result->SetStringField(TEXT("reason"), TEXT("failed to get UInputSettings"));
		return Result;
	}

	// Idempotent check: if an identical mapping already exists, report
	// success with alreadyExists=true so test re-runs do not fail.
	const FName ActionFName(*ActionName);
	for (const FInputActionKeyMapping& M : InputSettings->GetActionMappings())
	{
		if (M.ActionName == ActionFName
			&& M.Key == Key
			&& M.bShift == bShift
			&& M.bCtrl == bCtrl
			&& M.bAlt == bAlt
			&& M.bCmd == bCmd)
		{
			Result->SetBoolField(TEXT("added"), true);
			Result->SetBoolField(TEXT("alreadyExists"), true);
			return Result;
		}
	}

	InputSettings->AddActionMapping(FInputActionKeyMapping(ActionFName, Key, bShift, bCtrl, bAlt, bCmd));
	InputSettings->SaveKeyMappings();

	Result->SetBoolField(TEXT("added"), true);
	Result->SetBoolField(TEXT("alreadyExists"), false);
	return Result;
}

// ---------------------------------------------------------------------------
// HandleAddAxisMapping
//
// Registers an axis-to-key mapping (with scale) in the project Input
// Settings so that K2Node_InputAxisEvent nodes referencing this axis name
// can bind at runtime.  Same validation / idempotency approach as
// HandleAddActionMapping.
//
// Payload keys:
//   axis  - the axis name (FName, e.g. "Move")
//   key   - the key name (e.g. "D", "W")
//   scale - optional float scale (default 1.0)
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleAddAxisMapping(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString AxisName;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("axis"), AxisName) || AxisName.IsEmpty())
	{
		Result->SetBoolField(TEXT("added"), false);
		Result->SetStringField(TEXT("reason"), TEXT("missing or empty 'axis' field"));
		return Result;
	}

	FString KeyName;
	if (!Payload->TryGetStringField(TEXT("key"), KeyName) || KeyName.IsEmpty())
	{
		Result->SetBoolField(TEXT("added"), false);
		Result->SetStringField(TEXT("reason"), TEXT("missing or empty 'key' field"));
		return Result;
	}

	double Scale = 1.0;
	Payload->TryGetNumberField(TEXT("scale"), Scale);

	const FKey Key(*KeyName);
	if (!Key.IsValid())
	{
		Result->SetBoolField(TEXT("added"), false);
		Result->SetStringField(TEXT("reason"),
			FString::Printf(TEXT("unknown key '%s'"), *KeyName));
		return Result;
	}

	UInputSettings* InputSettings = GetMutableDefault<UInputSettings>();
	if (InputSettings == nullptr)
	{
		Result->SetBoolField(TEXT("added"), false);
		Result->SetStringField(TEXT("reason"), TEXT("failed to get UInputSettings"));
		return Result;
	}

	// Idempotent check: same axis name + key + scale.
	const FName AxisFName(*AxisName);
	const float ScaleFloat = static_cast<float>(Scale);
	for (const FInputAxisKeyMapping& M : InputSettings->GetAxisMappings())
	{
		if (M.AxisName == AxisFName
			&& M.Key == Key
			&& FMath::IsNearlyEqual(M.Scale, ScaleFloat))
		{
			Result->SetBoolField(TEXT("added"), true);
			Result->SetBoolField(TEXT("alreadyExists"), true);
			return Result;
		}
	}

	InputSettings->AddAxisMapping(FInputAxisKeyMapping(AxisFName, Key, ScaleFloat));
	InputSettings->SaveKeyMappings();

	Result->SetBoolField(TEXT("added"), true);
	Result->SetBoolField(TEXT("alreadyExists"), false);
	return Result;
}
