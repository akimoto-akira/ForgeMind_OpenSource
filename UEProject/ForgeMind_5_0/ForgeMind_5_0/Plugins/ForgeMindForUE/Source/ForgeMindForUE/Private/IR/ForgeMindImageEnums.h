// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// UE-side enum declarations for the image authoring domain.
//
// These UENUMs are the single source of truth for the bounded values of
// image op parameters. The executor validates against them (invalid text is
// refused, never silently mapped to a default), and the bridge exposes them
// so the DSL layer can recognize enum members on the authoring side.

#pragma once

#include "CoreMinimal.h"
#include "ForgeMindImageEnums.generated.h"

/** Noise generation algorithm (Image op `Noise.Type`). */
UENUM(BlueprintType)
enum class EForgeMindNoiseType : uint8
{
	/** Single-frequency value noise. */
	Value,

	/** Fractal Brownian motion over value noise. */
	FBM,
};

/**
 * The explicit set of UENUM types the DSL layer must recognize.
 *
 * C++ UENUMs are compile-time types with no global runtime registry, so they
 * cannot be discovered by TObjectIterator; only UEnum *assets* can. This
 * central table is the discoverable bridge between the two sides: add every
 * DSL-visible image enum here and the bridge exposes it via list_enums.
 */
struct FForgeMindImageEnums
{
	struct FEntry
	{
		const TCHAR* Name;       // C++ enum name, e.g. "EForgeMindNoiseType"
		const TCHAR* Parameter;  // canonical parameter key, e.g. "noise.type"
		UEnum* (*GetType)();     // StaticEnum<T>() wrapper
	};

	static const TArray<FEntry>& All();
};
