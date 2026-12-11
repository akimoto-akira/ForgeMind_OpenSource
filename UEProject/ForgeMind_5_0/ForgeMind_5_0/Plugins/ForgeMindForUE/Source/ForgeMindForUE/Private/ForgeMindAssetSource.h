// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// Import-source tagging for IR domains (YDoc UE 5.0 common ground contract, sections 7.3/7.4).
//
// An asset materialised from a canonical IR carries the path of its snapshot
// in its import source. That path is the ONLY discriminator the content
// browser context menu uses to decide whether the instruction-level editor
// applies to an asset - not the asset class, not a name convention, not a
// project-wide switch. The path is stored project-relative so a moved project
// still matches.

#pragma once

#include "CoreMinimal.h"

class UObject;

namespace ForgeMindAssetSource
{
	/**
	 * Writes the snapshot path of Domain/AssetPath into the asset's import
	 * source (project-relative, POSIX separators). Returns false when the
	 * asset class has no import source to carry it.
	 */
	bool SetSnapshotSource(UObject* Asset, const FString& Domain, const FString& AssetPath);

	/** Stored import-source path; empty when the asset carries none. */
	FString GetSnapshotSource(const UObject* Asset);

	/**
	 * Domain root of a stored import-source path ("imaging" / "modeling" /
	 * "character"), empty when the path is not exactly under
	 * ".forgemind/<domain-root>/".
	 */
	FString DomainOfSource(const FString& Source);
}
