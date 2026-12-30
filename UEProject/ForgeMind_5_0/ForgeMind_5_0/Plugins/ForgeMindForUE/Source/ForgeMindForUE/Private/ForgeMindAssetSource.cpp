// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

#include "ForgeMindAssetSource.h"

#include "EditorFramework/AssetImportData.h"
#include "Engine/StaticMesh.h"
#include "Engine/Texture.h"
#include "IR/ForgeMindSnapshotStore.h"
#include "Misc/Paths.h"
#include "UObject/UObjectGlobals.h"

namespace
{
	/** Project-relative form of a project path, POSIX separated. */
	FString ToProjectRelative(const FString& AbsolutePath)
	{
		FString Relative = AbsolutePath;
		FPaths::MakePathRelativeTo(Relative, *FPaths::ProjectDir());
		Relative.ReplaceInline(TEXT("\\"), TEXT("/"));
		while (Relative.StartsWith(TEXT("./")))
		{
			Relative.RightChopInline(2);
		}
		return Relative;
	}

	UAssetImportData* ImportDataOf(UObject* Asset)
	{
		if (UTexture* Texture = Cast<UTexture>(Asset)) return Texture->AssetImportData;
		if (UStaticMesh* Mesh = Cast<UStaticMesh>(Asset)) return Mesh->GetAssetImportData();
		return nullptr;
	}

	const UAssetImportData* ImportDataOf(const UObject* Asset)
	{
		if (const UTexture* Texture = Cast<UTexture>(Asset)) return Texture->AssetImportData;
		if (const UStaticMesh* Mesh = Cast<UStaticMesh>(Asset)) return Mesh->GetAssetImportData();
		return nullptr;
	}

	void SetImportDataOf(UObject* Asset, UAssetImportData* ImportData)
	{
		if (UTexture* Texture = Cast<UTexture>(Asset)) { Texture->AssetImportData = ImportData; }
		else if (UStaticMesh* Mesh = Cast<UStaticMesh>(Asset)) { Mesh->SetAssetImportData(ImportData); }
	}
}

bool ForgeMindAssetSource::SetSnapshotSource(UObject* Asset, const FString& Domain, const FString& AssetPath)
{
#if WITH_EDITORONLY_DATA
	// Materialised IR domains: imaging (UTexture) and modeling (UStaticMesh).
	// The stored import-source path is the content-browser context menu's
	// discriminator for the instruction-level editor.
	if (ImportDataOf(Asset) == nullptr && !Cast<UTexture>(Asset) && !Cast<UStaticMesh>(Asset))
	{
		return false;
	}

	const FString Source = ToProjectRelative(FForgeMindSnapshotStore::SnapshotFilePath(Domain, AssetPath));
	UAssetImportData* ImportData = ImportDataOf(Asset);
	if (ImportData != nullptr && ImportData->GetSourceData().SourceFiles.Num() > 0
		&& ImportData->GetSourceData().SourceFiles[0].RelativeFilename == Source)
	{
		// Re-apply happens on every step edit; keep the tag stable so the
		// package is not re-dirtied for an unchanged path.
		return true;
	}
	if (ImportData == nullptr)
	{
		ImportData = NewObject<UAssetImportData>(Asset);
		SetImportDataOf(Asset, ImportData);
	}

	TArray<FAssetImportInfo::FSourceFile> Files;
	Files.Emplace(Source, FDateTime::UtcNow());
	ImportData->SetSourceFiles(MoveTemp(Files));
	return true;
#else
	return false;
#endif
}

FString ForgeMindAssetSource::GetSnapshotSource(const UObject* Asset)
{
#if WITH_EDITORONLY_DATA
	const UAssetImportData* ImportData = ImportDataOf(Asset);
	if (ImportData == nullptr)
	{
		return FString();
	}
	const FAssetImportInfo& Info = ImportData->GetSourceData();
	return Info.SourceFiles.Num() > 0 ? Info.SourceFiles[0].RelativeFilename : FString();
#else
	return FString();
#endif
}

FString ForgeMindAssetSource::DomainOfSource(const FString& Source)
{
	FString Normalized = Source;
	Normalized.ReplaceInline(TEXT("\\"), TEXT("/"));

	const TArray<FString> Roots = {
		FForgeMindSnapshotStore::DomainRootImaging(),
		FForgeMindSnapshotStore::DomainRootModeling(),
		FForgeMindSnapshotStore::DomainRootCharacter(),
	};
	for (const FString& Root : Roots)
	{
		const FString Prefix = FString::Printf(TEXT(".forgemind/%s/"), *Root);
		if (Normalized.StartsWith(Prefix, ESearchCase::IgnoreCase))
		{
			return Root;
		}
	}
	return FString();
}
