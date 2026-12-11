// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// Editor-state snapshot store (YDoc UE 5.0 common ground contract, section 3).
//
// Every new domain (character / imaging / modeling) keeps its editor-state
// pipeline under ProjectRoot/.forgemind/<domain-root>/ as JSON files next to
// Content/. The store owns the shared lifecycle: write on apply success,
// whole-file replace on update, delete together with the engine asset, and
// read-back for get_asset_ir. The bridge keeps no in-memory copy - get always
// reads from disk so a session restart or another day finds the same pipeline.

#pragma once

#include "CoreMinimal.h"
#include "Dom/JsonObject.h"

/**
 * Domain-scoped snapshot persistence shared by all IR domains.
 * All methods are static; state lives only in the files themselves.
 */
class FForgeMindSnapshotStore
{
public:
	/** Domain root names (contract section 2). */
	static FString DomainRootCharacter() { return TEXT("character"); }
	static FString DomainRootImaging()   { return TEXT("imaging"); }
	static FString DomainRootModeling()  { return TEXT("modeling"); }

	/** ProjectRoot/.forgemind/<domain> - created on demand. */
	static FString SnapshotDir(const FString& Domain);

	/**
	 * File path for one asset's snapshot. The asset path is converted to a
	 * safe file name (contract section 2: path-safe naming, like the
	 * character domain's "<path to safe name>.json"), suffixed ".pipeline.json".
	 */
	static FString SnapshotFilePath(const FString& Domain, const FString& AssetPath);

	static bool SnapshotExists(const FString& Domain, const FString& AssetPath);

	/** Writes (or whole-file replaces) one snapshot. UTF-8 JSON on disk. */
	static bool SaveSnapshot(const FString& Domain, const FString& AssetPath,
		const TSharedRef<FJsonObject>& Snapshot, FString& OutError);

	/** Loads one snapshot; nullptr when absent or unparsable (OutError set). */
	static TSharedPtr<FJsonObject> LoadSnapshot(const FString& Domain, const FString& AssetPath, FString& OutError);

	/** Deletes one snapshot file; false when it existed but could not be removed. */
	static bool DeleteSnapshot(const FString& Domain, const FString& AssetPath, FString& OutError);
};
