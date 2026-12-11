// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

#include "ForgeMindSnapshotStore.h"

#include "HAL/FileManager.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"

namespace
{
	/**
	 * One asset path -> one snapshot file name. Every path separator and
	 * character outside [A-Za-z0-9._-] is replaced with '_' so a path such as
	 * /Game/Tests/IMG5_0/Editor_Param_A becomes
	 * _Game_Tests_IMG5_0_Editor_Param_A.pipeline.json - the same
	 * "path to safe name" rule the character domain's snapshot uses, which keeps
	 * same-named assets in different folders from colliding.
	 */
	FString SafeNameFromPath(const FString& AssetPath)
	{
		FString Safe;
		for (const TCHAR Char : AssetPath)
		{
			const bool bKeep = FChar::IsAlnum(Char) || Char == TEXT('_') || Char == TEXT('.') || Char == TEXT('-');
			Safe += bKeep ? Char : TEXT('_');
		}
		return Safe;
	}
}

FString FForgeMindSnapshotStore::SnapshotDir(const FString& Domain)
{
	const FString Dir = FPaths::ProjectDir() / TEXT(".forgemind") / Domain;
	if (!IFileManager::Get().DirectoryExists(*Dir))
	{
		IFileManager::Get().MakeDirectory(*Dir, /*Tree=*/true);
	}
	return Dir;
}

FString FForgeMindSnapshotStore::SnapshotFilePath(const FString& Domain, const FString& AssetPath)
{
	return SnapshotDir(Domain) / (SafeNameFromPath(AssetPath) + TEXT(".pipeline.json"));
}

bool FForgeMindSnapshotStore::SnapshotExists(const FString& Domain, const FString& AssetPath)
{
	return IFileManager::Get().FileExists(*SnapshotFilePath(Domain, AssetPath));
}

bool FForgeMindSnapshotStore::SaveSnapshot(const FString& Domain, const FString& AssetPath,
	const TSharedRef<FJsonObject>& Snapshot, FString& OutError)
{
	const FString FilePath = SnapshotFilePath(Domain, AssetPath);
	FString Json;
	const TSharedRef<TJsonWriter<>> Writer = TJsonWriterFactory<>::Create(&Json);
	if (!FJsonSerializer::Serialize(Snapshot, Writer))
	{
		OutError = TEXT("Failed to serialize the editor-state snapshot");
		return false;
	}
	if (!FFileHelper::SaveStringToFile(Json, *FilePath, FFileHelper::EEncodingOptions::ForceUTF8WithoutBOM))
	{
		OutError = FString::Printf(TEXT("Failed to write the editor-state snapshot to '%s'"), *FilePath);
		return false;
	}
	return true;
}

TSharedPtr<FJsonObject> FForgeMindSnapshotStore::LoadSnapshot(const FString& Domain, const FString& AssetPath, FString& OutError)
{
	const FString FilePath = SnapshotFilePath(Domain, AssetPath);
	if (!IFileManager::Get().FileExists(*FilePath))
	{
		OutError = FString::Printf(TEXT("No editor-state snapshot at '%s'"), *FilePath);
		return nullptr;
	}
	FString Json;
	if (!FFileHelper::LoadFileToString(Json, *FilePath))
	{
		OutError = FString::Printf(TEXT("Failed to read the editor-state snapshot '%s'"), *FilePath);
		return nullptr;
	}
	TSharedPtr<FJsonObject> Snapshot;
	const TSharedRef<TJsonReader<>> Reader = TJsonReaderFactory<>::Create(Json);
	if (!FJsonSerializer::Deserialize(Reader, Snapshot) || !Snapshot.IsValid())
	{
		OutError = FString::Printf(TEXT("Editor-state snapshot '%s' is not valid JSON"), *FilePath);
		return nullptr;
	}
	return Snapshot;
}

bool FForgeMindSnapshotStore::DeleteSnapshot(const FString& Domain, const FString& AssetPath, FString& OutError)
{
	const FString FilePath = SnapshotFilePath(Domain, AssetPath);
	if (!IFileManager::Get().FileExists(*FilePath))
	{
		// Deleting a missing snapshot is a no-op, not an error: the caller
		// distinguishes "asset existed without snapshot" via SnapshotExists.
		return true;
	}
	if (!IFileManager::Get().Delete(*FilePath))
	{
		OutError = FString::Printf(TEXT("Failed to delete the editor-state snapshot '%s'"), *FilePath);
		return false;
	}
	return true;
}
