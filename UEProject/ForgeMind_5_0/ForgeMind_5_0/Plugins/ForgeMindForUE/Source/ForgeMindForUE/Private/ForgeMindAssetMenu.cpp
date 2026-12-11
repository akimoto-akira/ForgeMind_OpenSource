// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

#include "ForgeMindAssetMenu.h"

#include "AssetData.h"
#include "ContentBrowserModule.h"
#include "ForgeMindAssetSource.h"
#include "ForgeMindIrEditorWindow.h"
#include "Framework/Commands/UIAction.h"
#include "Framework/MultiBox/MultiBoxBuilder.h"
#include "Framework/MultiBox/MultiBoxExtender.h"
#include "Modules/ModuleManager.h"
#include "Styling/SlateTypes.h"

#define LOCTEXT_NAMESPACE "ForgeMindAssetMenu"

namespace
{
	FText EditorLabel(const FString& Domain)
	{
		if (Domain == TEXT("imaging"))
		{
			return LOCTEXT("OpenImageEditor", "Open ForgeMind Image Editor");
		}
		if (Domain == TEXT("modeling"))
		{
			return LOCTEXT("OpenModelingEditor", "Open ForgeMind Modeling Editor");
		}
		if (Domain == TEXT("character"))
		{
			return LOCTEXT("OpenCharacterEditor", "Open ForgeMind Character Editor");
		}
		return LOCTEXT("OpenIrEditor", "Open ForgeMind Instruction Editor");
	}

	FText EditorTooltip()
	{
		return LOCTEXT("OpenIrEditor_Tooltip",
			"Opens the instruction-level IR editor bound to this asset's .forgemind snapshot");
	}

	/**
	 * First selected asset whose import source sits under a .forgemind domain
	 * root. Loading the asset is required because the import source lives on
	 * the asset object, not in registry tags.
	 */
	bool FindTaggedSelection(const TArray<FAssetData>& SelectedAssets,
		FString& OutDomain, FString& OutAssetPath, FString& OutSnapshot)
	{
		for (const FAssetData& Data : SelectedAssets)
		{
			const UObject* Asset = Data.GetAsset();
			const FString Source = ForgeMindAssetSource::GetSnapshotSource(Asset);
			const FString Domain = ForgeMindAssetSource::DomainOfSource(Source);
			if (Domain.IsEmpty())
			{
				continue;
			}
			OutDomain = Domain;
			// Snapshot file names are derived from the package path, so pass
			// PackageName (no ".ObjectName" suffix) rather than ObjectPath.
			OutAssetPath = Data.PackageName.ToString();
			OutSnapshot = Source;
			return true;
		}
		return false;
	}
}

void FForgeMindAssetMenu::Register()
{
	FContentBrowserModule& Module = FModuleManager::LoadModuleChecked<FContentBrowserModule>(TEXT("ContentBrowser"));
	TArray<FContentBrowserMenuExtender_SelectedAssets>& Extenders = Module.GetAllAssetViewContextMenuExtenders();
	Extenders.Add(FContentBrowserMenuExtender_SelectedAssets::CreateRaw(this, &FForgeMindAssetMenu::OnExtendAssetContextMenu));
	ExtenderHandle = Extenders.Last().GetHandle();
}

void FForgeMindAssetMenu::Unregister()
{
	if (!ExtenderHandle.IsValid())
	{
		return;
	}
	FContentBrowserModule& Module = FModuleManager::LoadModuleChecked<FContentBrowserModule>(TEXT("ContentBrowser"));
	TArray<FContentBrowserMenuExtender_SelectedAssets>& Extenders = Module.GetAllAssetViewContextMenuExtenders();
	const FDelegateHandle Handle = ExtenderHandle;
	Extenders.RemoveAll([Handle](const FContentBrowserMenuExtender_SelectedAssets& Delegate)
	{
		return Delegate.GetHandle() == Handle;
	});
	ExtenderHandle.Reset();
}

TSharedRef<FExtender> FForgeMindAssetMenu::OnExtendAssetContextMenu(const TArray<FAssetData>& SelectedAssets)
{
	TSharedRef<FExtender> Extender = MakeShared<FExtender>();

	FString Domain;
	FString AssetPath;
	FString Snapshot;
	if (!FindTaggedSelection(SelectedAssets, Domain, AssetPath, Snapshot))
	{
		// No tagged asset in the selection: contribute nothing, so the entry is
		// absent rather than disabled.
		return Extender;
	}

	Extender->AddMenuExtension(
		TEXT("CommonAssetActions"),
		EExtensionHook::After,
		nullptr,
		FMenuExtensionDelegate::CreateLambda([Domain, AssetPath, Snapshot](FMenuBuilder& MenuBuilder)
		{
			MenuBuilder.AddMenuEntry(
				EditorLabel(Domain),
				EditorTooltip(),
				FSlateIcon(),
				FUIAction(FExecuteAction::CreateLambda([Domain, AssetPath, Snapshot]()
				{
					ShowForgeMindIrEditorWindow(Domain, AssetPath, Snapshot);
				})));
		}));

	return Extender;
}

#undef LOCTEXT_NAMESPACE
