// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using UnrealBuildTool;

public class ForgeMindForUE : ModuleRules
{
    public ForgeMindForUE(ReadOnlyTargetRules Target) : base(Target)
    {
        PCHUsage = ModuleRules.PCHUsageMode.UseExplicitOrSharedPCHs;

        PublicIncludePaths.AddRange(
            new string[] {
				// ... add public include paths required here ...
			}
            );


        PrivateIncludePaths.AddRange(
    new string[] {
    }
    );


        PublicDependencyModuleNames.AddRange(
            new string[]
            {
                "Core",
				// ... add other public dependencies that you statically link with here ...
			}
            );


        PrivateDependencyModuleNames.AddRange(
            new string[]
            {
                "CoreUObject",
                "Engine",
                "RenderCore",
                "RHI",
                "Slate",
                "SlateCore",
			// Configurable hotkey graph layout: FInputChord / EKeys key matching
			"InputCore",
				// ForgeMind bridge: TCP channel, JSON envelope, .uproject path
				"Networking",
                "Sockets",
                "Json",
				// get_actor_details: FJsonObjectConverter reflection-based property dump
				"JsonUtilities",
                "Projects",
				// Editor state + command handlers (open_asset / exec_console)
				"UnrealEd",
				// set_pie quickLaunch: ITargetPlatformManagerModule / ITargetPlatform for the local launcher device
				"TargetPlatform",
				// set_pie viewport mode: FLevelEditorModule::GetFirstActiveViewport
				"LevelEditor",
				// hot_reload: IHotReloadInterface / ILiveCodingModule for module recompilation
				"HotReload",
				"LiveCoding",
				// message_log_write/open: FMessageLog / FMessageLogModule
				"MessageLog",
				// source_control_is_enabled/query_state: ISourceControlModule / provider
				"SourceControl",
				// quit_editor: IMainFrameModule::RequestCloseEditor graceful shutdown
				"MainFrame",
				// create_blueprint: FAssetRegistryModule::AssetCreated registration
				"AssetRegistry",
				// sync_browser_to_assets: FContentBrowserModule::SyncBrowserToAssets
				"ContentBrowser",
				// automation driver commands: IAutomationDriverModule / By / IDriverElement
				"AutomationDriver",
				// image authoring executor: external Source decode via ImageWrapper
				"ImageWrapper",
				// modeling executor: FDynamicMesh3 + geometry operators for the 14 hard-surface ops
				"GeometryCore",
				"DynamicMesh",
				"GeometryAlgorithms",
				"ModelingOperators",
				// StaticMesh materialization: FMeshDescription vertex/polygon fill
				"MeshDescription",
				"StaticMeshDescription",
				// add_blueprint_variable: UEdGraphSchema_K2 pin category constants
				"BlueprintGraph",
				// instruction-level editor panel: IDetailsView / FPropertyEditorModule
				"PropertyEditor",
			// Wire style: FKismetConnectionDrawingPolicy + FNodeFactory injection
			"GraphEditor",
			// Material graph wire style: FSubstrateWidget, UMaterialGraphSchema
			"MaterialEditor",
				// Wire style settings surfaced in Editor Preferences
			"DeveloperSettings",
				// modeling instruction editor 3D preview: FAdvancedPreviewScene lighting rig
				"AdvancedPreviewScene",
				// create_blueprint: UWidgetBlueprint (WidgetBlueprint.h lives in UMGEditor)
				"UMGEditor",
			// create_blueprint: UWidgetBlueprintGeneratedClass / UUserWidget
			"UMG",
			// widget animation IR: UWidgetAnimation holds a UMovieScene, and UMovieScene
			// (NewObject<UMovieScene>, SetPlaybackRange, the StaticClass accessor) is
			// MOVIESCENE_API, not part of UMG - without it the widget IR handler compiles
			// and then fails to link with three LNK2019 on UMovieScene members.
			"MovieScene",
			// apply_asset_ir: IAssetTools for factory-driven asset creation
			"AssetTools",
			// apply_asset_ir: PhysicalMaterials/PhysicalMaterial.h
			"PhysicsCore",
			// apply_asset_ir: UBehaviorTree (BehaviorTree.h)
			"AIModule",
			// apply_asset_ir: UBehaviorTreeFactory (BehaviorTreeFactory.h)
			"BehaviorTreeEditor",
			// main menu entry + About window (UToolMenus / SWindow)
			"ToolMenus",
				// ... add private dependencies that your module statically link with here --
			}
            );


        // image authoring Text op: CPU glyph rasterization from UFont's
        // underlying font file, using UE's own FreeType backend (same as
        // Slate). The helper also adds zlib/libPNG transitive dependencies.
        if (Target.Type != TargetType.Server && Target.bCompileFreeType)
        {
            AddEngineThirdPartyPrivateStaticDependencies(Target, "FreeType2");
            // FreeType2 is an External module: its own private zlib/UElibPNG deps
            // do not propagate to us. freetype.lib references both symbols sets.
            AddEngineThirdPartyPrivateStaticDependencies(Target, "zlib");
            AddEngineThirdPartyPrivateStaticDependencies(Target, "UElibPNG");
            PrivateDefinitions.Add("WITH_FREETYPE=1");
        }
        else
        {
            PrivateDefinitions.Add("WITH_FREETYPE=0");
        }

        DynamicallyLoadedModuleNames.AddRange(
            new string[]
            {
				// ... add any modules that your module loads dynamically here ...
			}
            );
    }
}