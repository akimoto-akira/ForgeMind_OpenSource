// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// Per-command property schemas for the instruction-level editor panel
// (YDoc UE 5.0 common ground contract, section 7).
//
// The panel binds a real IDetailsView to one of these transient objects, so
// every parameter is edited with the engine's own detail widgets (check box,
// spin box, colour picker, array editor) instead of hand-built controls.
//
// One class per pipeline command, holding exactly the parameter keys the
// executor accepts (image authoring DSL syntax doc section 3.3). Property names are
// PascalCase and the JSON side is snake_case; ForgeMindIrStepParams converts
// between the two by inserting '_' before each upper-case letter.

#pragma once

#include "CoreMinimal.h"
#include "UObject/Object.h"
#include "UObject/SoftObjectPtr.h"
#include "IR/ForgeMindImageEnums.h"

class UTexture2D;
class UFont;

#include "ForgeMindIrStepParams.generated.h"

/** rect: [x, y, width, height] */
USTRUCT()
struct FForgeMindIrRect
{
	GENERATED_BODY()

	UPROPERTY(EditAnywhere, Category = "Rect") float X = 0.f;
	UPROPERTY(EditAnywhere, Category = "Rect") float Y = 0.f;
	UPROPERTY(EditAnywhere, Category = "Rect") float Width = 0.f;
	UPROPERTY(EditAnywhere, Category = "Rect") float Height = 0.f;
};

/** One gradient stop: [position, [r, g, b, a]] */
USTRUCT()
struct FForgeMindIrGradientStop
{
	GENERATED_BODY()

	UPROPERTY(EditAnywhere, Category = "Stop") float Position = 0.f;
	UPROPERTY(EditAnywhere, Category = "Stop") FLinearColor Color = FLinearColor::White;
};

/** source: path / source_hash / name */
UCLASS(Transient)
class UForgeMindStepSource : public UObject
{
	GENERATED_BODY()

public:
	// Asset reference: the details panel shows a UTexture2D picker instead of
	// a raw path box. IR still carries the path string (see StepParams.cpp).
	UPROPERTY(EditAnywhere, Category = "Parameters") TSoftObjectPtr<UTexture2D> Path;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString SourceHash;
	UPROPERTY(EditAnywhere, Category = "Parameters") FVector2D Position = FVector2D::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Parameters") float Scale = 1.f;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** fill_rect: rect / color / name */
UCLASS(Transient)
class UForgeMindStepFillRect : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") FForgeMindIrRect Rect;
	UPROPERTY(EditAnywhere, Category = "Parameters") FLinearColor Color = FLinearColor::Black;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** draw_rect: rect / color / thickness / name */
UCLASS(Transient)
class UForgeMindStepDrawRect : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") FForgeMindIrRect Rect;
	UPROPERTY(EditAnywhere, Category = "Parameters") FLinearColor Color = FLinearColor::White;
	UPROPERTY(EditAnywhere, Category = "Parameters") float Thickness = 1.f;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** draw_line: from / to / color / thickness / name */
UCLASS(Transient)
class UForgeMindStepDrawLine : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") FVector2D From = FVector2D::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Parameters") FVector2D To = FVector2D::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Parameters") FLinearColor Color = FLinearColor::White;
	UPROPERTY(EditAnywhere, Category = "Parameters") float Thickness = 1.f;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** draw_triangle: points / color / name */
UCLASS(Transient)
class UForgeMindStepDrawTriangle : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") TArray<FVector2D> Points;
	UPROPERTY(EditAnywhere, Category = "Parameters") FLinearColor Color = FLinearColor::White;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** draw_ellipse: center / radius / segments / color / fill / name */
UCLASS(Transient)
class UForgeMindStepDrawEllipse : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") FVector2D Center = FVector2D::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Parameters") FVector2D Radius = FVector2D::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Parameters") int32 Segments = 32;
	UPROPERTY(EditAnywhere, Category = "Parameters") FLinearColor Color = FLinearColor::White;
	UPROPERTY(EditAnywhere, Category = "Parameters") bool Fill = true;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** draw_polygon: points / color / fill / name */
UCLASS(Transient)
class UForgeMindStepDrawPolygon : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") TArray<FVector2D> Points;
	UPROPERTY(EditAnywhere, Category = "Parameters") FLinearColor Color = FLinearColor::White;
	UPROPERTY(EditAnywhere, Category = "Parameters") bool Fill = true;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** gradient: type / from / to / stops / name */
UCLASS(Transient)
class UForgeMindStepGradient : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Type;
	UPROPERTY(EditAnywhere, Category = "Parameters") FVector2D From = FVector2D::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Parameters") FVector2D To = FVector2D::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Parameters") TArray<FForgeMindIrGradientStop> Stops;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** noise: type / seed / scale / octaves / name */
UCLASS(Transient)
class UForgeMindStepNoise : public UObject
{
	GENERATED_BODY()

public:
	// UE UENUM: the details panel shows a drop-down instead of a free-text box.
	UPROPERTY(EditAnywhere, Category = "Parameters") EForgeMindNoiseType Type = EForgeMindNoiseType::Value;
	UPROPERTY(EditAnywhere, Category = "Parameters") int32 Seed = 0;
	UPROPERTY(EditAnywhere, Category = "Parameters") float Scale = 1.f;
	UPROPERTY(EditAnywhere, Category = "Parameters") int32 Octaves = 1;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** voronoi: seed / scale / feature / name */
UCLASS(Transient)
class UForgeMindStepVoronoi : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") int32 Seed = 0;
	UPROPERTY(EditAnywhere, Category = "Parameters") float Scale = 1.f;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Feature;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** poisson_scatter: count / seed / radius_range / aspect_range / shape / name */
UCLASS(Transient)
class UForgeMindStepPoissonScatter : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") int32 Count = 0;
	UPROPERTY(EditAnywhere, Category = "Parameters") int32 Seed = 0;
	UPROPERTY(EditAnywhere, Category = "Parameters") FVector2D RadiusRange = FVector2D(1.0, 1.0);
	UPROPERTY(EditAnywhere, Category = "Parameters") FVector2D AspectRange = FVector2D(1.0, 1.0);
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Shape;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** height_field: source / profile / edge_falloff / name */
UCLASS(Transient)
class UForgeMindStepHeightField : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Source;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Profile;
	UPROPERTY(EditAnywhere, Category = "Parameters") float EdgeFalloff = 0.f;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** height_to_normal: source / strength / name */
UCLASS(Transient)
class UForgeMindStepHeightToNormal : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Source;
	UPROPERTY(EditAnywhere, Category = "Parameters") float Strength = 1.f;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** channel_pack: r / g / b / a */
UCLASS(Transient)
class UForgeMindStepChannelPack : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") FString R;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString G;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString B;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString A;
};

/** blend: base / layer / mask / blend_mode / opacity */
UCLASS(Transient)
class UForgeMindStepBlend : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Base;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Layer;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Mask;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString BlendMode;
	UPROPERTY(EditAnywhere, Category = "Parameters") float Opacity = 1.f;
};

/** text: text / font_path / font_hash / size / color / name */
UCLASS(Transient)
class UForgeMindStepText : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Text;
	// Asset reference: UFont picker in the details panel; IR keeps the path string.
	UPROPERTY(EditAnywhere, Category = "Parameters") TSoftObjectPtr<UFont> FontPath;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString FontHash;
	UPROPERTY(EditAnywhere, Category = "Parameters") int32 Size = 12;
	UPROPERTY(EditAnywhere, Category = "Parameters") FVector2D Position = FVector2D::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Parameters") FLinearColor Color = FLinearColor::White;
	UPROPERTY(EditAnywhere, Category = "Parameters") FString Name;
};

/** Generic editable parameter schema for modeling pipeline commands. */
UCLASS(Transient)
class UForgeMindStepGeneric : public UObject
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, Category = "Identity") FString Name;
	UPROPERTY(EditAnywhere, Category = "Identity") FString On;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Target;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Base;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Path;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Proto;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Text;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Unit;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Mode;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Axis;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Type;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Edges;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Faces;
	UPROPERTY(EditAnywhere, Category = "Identity") FString Role;

	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Size = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Location = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Step = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Center = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Normal = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Color = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Low = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector High = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Up = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector At = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Point = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Sun = FVector::ZeroVector;
	UPROPERTY(EditAnywhere, Category = "Vectors") FVector Shadow = FVector::ZeroVector;

	UPROPERTY(EditAnywhere, Category = "Scalars") float Radius = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float R0 = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float R1 = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Height = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Width = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Depth = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Amount = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Thickness = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Segments = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Count = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Subdiv = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Levels = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float T = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Ratio = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float VoxelSize = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Offset = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Margin = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Angle = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Factor = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Alpha = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Metallic = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Roughness = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Transmission = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Ambient = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Ao = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Steps = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float X = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Y = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Z = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Sx = 1.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Sy = 1.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Sz = 1.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Value = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float M = 0.f;
	UPROPERTY(EditAnywhere, Category = "Scalars") float Fov = 0.f;

	UPROPERTY(EditAnywhere, Category = "Rotation") FRotator Rotation = FRotator::ZeroRotator;

	UPROPERTY(EditAnywhere, Category = "Switches") bool OpenTop = false;
	UPROPERTY(EditAnywhere, Category = "Switches") bool ClearInner = false;
	UPROPERTY(EditAnywhere, Category = "Switches") bool Closed = false;
	UPROPERTY(EditAnywhere, Category = "Switches") bool Multiply = false;
	UPROPERTY(EditAnywhere, Category = "Switches") bool DoubleSided = false;
	UPROPERTY(EditAnywhere, Category = "Switches") bool Weighted = false;
	UPROPERTY(EditAnywhere, Category = "Switches") bool Crease = false;
};

namespace ForgeMindIrStepParams
{
	/**
	 * A fresh transient schema object for one command: the dedicated image
	 * command schema when known, otherwise the generic modeling parameter
	 * schema. Only keys already present in the snapshot step are written back.
	 */
	UObject* CreateForOp(const FString& Op);

	/** Fills the schema object from one snapshot step (missing keys keep defaults). */
	void FillFromJson(UObject* Params, const TSharedPtr<class FJsonObject>& Step);

	/** The schema object as snake_case JSON (only the declared parameters). */
	TSharedPtr<class FJsonObject> ToJson(const UObject* Params);
}
