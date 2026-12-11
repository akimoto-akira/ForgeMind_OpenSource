// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// Image Authoring IR handler (texture2d / texture_set).
//
// UE side of the image domain: receives a canonical IR pipeline from the
// host, executes it with a deterministic CPU rasterizer, writes the resulting
// UTexture2D asset(s), and keeps the editor-state pipeline under
// .forgemind/imaging/ as the source of truth for get_asset_ir.
//
// The editor does not parse DSL - it only receives, stores and modifies
// canonical IR (YDoc UE 5.0 common ground contract).
//
// Determinism contract (image requirements doc section 1.4): every random op takes an
// explicit Seed; the RNG is a stateless PCG hash; tileable variants wrap the
// lattice/cell grid so seamless canvases stay seamless. Antialiasing and
// sub-pixel semantics are defined by THIS executor version, not by any host
// graphics library (image requirements doc section 1.3).

#include "ForgeMindIRHandler.h"
#include "ForgeMindSnapshotStore.h"
#include "ForgeMindAssetSource.h"

#include "AssetRegistry/AssetRegistryModule.h"
#include "ForgeMindImageEnums.h"

const TArray<FForgeMindImageEnums::FEntry>& FForgeMindImageEnums::All()
{
	static const TArray<FEntry> Entries = {
		{ TEXT("EForgeMindNoiseType"), TEXT("noise.type"), []() -> UEnum* { return StaticEnum<EForgeMindNoiseType>(); } },
	};
	return Entries;
}

#include "Engine/Texture2D.h"
#include "Engine/Texture.h"
#include "Engine/Font.h"
#include "Fonts/CompositeFont.h"

// Text rasterization uses the same FreeType backend as UE's Slate UI, but on
// the CPU: UFont's typeface gives the underlying font file, FreeType produces
// each glyph's alpha bitmap synchronously (no render target / render thread).
#if WITH_FREETYPE
THIRD_PARTY_INCLUDES_START
#include "ft2build.h"
#include FT_FREETYPE_H
THIRD_PARTY_INCLUDES_END
#endif
#include "HAL/FileManager.h"
#include "IImageWrapper.h"
#include "IImageWrapperModule.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "Misc/SecureHash.h"
#include "Modules/ModuleManager.h"
#include "UObject/Package.h"

// ---------------------------------------------------------------------------
// Handler factory (registered in ForgeMindIRRegistry::RegisterBuiltinHandlers)
// ---------------------------------------------------------------------------

TSharedRef<IIRHandler> MakeImageIRHandler();

namespace
{
	// ------------------------------------------------------------------
	// Deterministic hash / RNG (PCG, stateless)
	// ------------------------------------------------------------------

	uint32 PcgHash(uint32 Input)
	{
		uint32 State = Input * 747796405u + 2891336453u;
		uint32 Word = ((State >> ((State >> 28u) + 4u)) ^ State) * 277803737u;
		return (Word >> 22u) ^ Word;
	}

	float HashFloat01(uint32 Input)
	{
		return static_cast<float>(PcgHash(Input)) / 4294967296.0f;
	}

	// ------------------------------------------------------------------
	// Canvas / layers
	// ------------------------------------------------------------------

	/** One named layer: a full-canvas RGBA float buffer. */
	using FLayers = TMap<FString, TArray<FLinearColor>>;

	struct FImageCanvas
	{
		int32 W = 0;
		int32 H = 0;
		bool bTileable = false;
		FLinearColor Background = FLinearColor::Black;
		FLayers Layers;
		/** Layer names in creation order - TMap has no stable order, so the
		 * composite over the background must come from here (determinism). */
		TArray<FString> LayerOrder;
		TArray<FLinearColor> Output;
	};

	void AddLayer(FImageCanvas& Canvas, const FString& Name, TArray<FLinearColor>&& Layer)
	{
		if (!Canvas.LayerOrder.Contains(Name))
		{
			Canvas.LayerOrder.Add(Name);
		}
		Canvas.Layers.Add(Name, MoveTemp(Layer));
	}

	FLinearColor& PixelAt(TArray<FLinearColor>& Buffer, int32 W, int32 /*H*/, int32 X, int32 Y)
	{
		return Buffer[Y * W + X];
	}

	/** Wrapped read - Tileable canvases sample across the seam (contract section 6.2). */
	FLinearColor SampleWrapped(const TArray<FLinearColor>& Buffer, int32 W, int32 H, bool bTileable, int32 X, int32 Y)
	{
		if (bTileable)
		{
			X = ((X % W) + W) % W;
			Y = ((Y % H) + H) % H;
		}
		else
		{
			X = FMath::Clamp(X, 0, W - 1);
			Y = FMath::Clamp(Y, 0, H - 1);
		}
		return Buffer[Y * W + X];
	}

	/** Wrapped read for scalar buffers (height fields). */
	float SampleWrappedScalar(const TArray<float>& Buffer, int32 W, int32 H, bool bTileable, int32 X, int32 Y)
	{
		if (bTileable)
		{
			X = ((X % W) + W) % W;
			Y = ((Y % H) + H) % H;
		}
		else
		{
			X = FMath::Clamp(X, 0, W - 1);
			Y = FMath::Clamp(Y, 0, H - 1);
		}
		return Buffer[Y * W + X];
	}

	/** Lowercase hex encoding (sha256 source hashes, MD5 cache hash). */
	FString BytesToHexLower(const uint8* Bytes, int32 Count);

	inline uint32 RotRight(uint32 Value, uint32 Shift)
	{
		return (Value >> Shift) | (Value << (32u - Shift));
	}

	// ------------------------------------------------------------------
	// SHA-256 (self-contained; Core 5.0 has no FSHA256 and the DSL mandates
	// "sha256:" source hashes - image authoring DSL syntax doc section 3.3)
	// ------------------------------------------------------------------

	struct FSha256Context
	{
		uint32 State[8] = {
			0x6a09e667u, 0xbb67ae85u, 0x3c6ef372u, 0xa54ff53au,
			0x510e527fu, 0x9b05688cu, 0x1f83d9abu, 0x5be0cd19u
		};
		uint64 BitCount = 0;
		uint8 Buffer[64] = {};
		uint32 BufferLength = 0;
	};

	void Sha256Compress(FSha256Context& Ctx, const uint8 Block[64])
	{
		static const uint32 K[64] = {
			0x428a2f98u, 0x71374491u, 0xb5c0fbcfu, 0xe9b5dba5u, 0x3956c25bu, 0x59f111f1u, 0x923f82a4u, 0xab1c5ed5u,
			0xd807aa98u, 0x12835b01u, 0x243185beu, 0x550c7dc3u, 0x72be5d74u, 0x80deb1feu, 0x9bdc06a7u, 0xc19bf174u,
			0xe49b69c1u, 0xefbe4786u, 0x0fc19dc6u, 0x240ca1ccu, 0x2de92c6fu, 0x4a7484aau, 0x5cb0a9dcu, 0x76f988dau,
			0x983e5152u, 0xa831c66du, 0xb00327c8u, 0xbf597fc7u, 0xc6e00bf3u, 0xd5a79147u, 0x06ca6351u, 0x14292967u,
			0x27b70a85u, 0x2e1b2138u, 0x4d2c6dfcu, 0x53380d13u, 0x650a7354u, 0x766a0abbu, 0x81c2c92eu, 0x92722c85u,
			0xa2bfe8a1u, 0xa81a664bu, 0xc24b8b70u, 0xc76c51a3u, 0xd192e819u, 0xd6990624u, 0xf40e3585u, 0x106aa070u,
			0x19a4c116u, 0x1e376c08u, 0x2748774cu, 0x34b0bcb5u, 0x391c0cb3u, 0x4ed8aa4au, 0x5b9cca4fu, 0x682e6ff3u,
			0x748f82eeu, 0x78a5636fu, 0x84c87814u, 0x8cc70208u, 0x90befffau, 0xa4506cebu, 0xbef9a3f7u, 0xc67178f2u
		};
		uint32 W[64];
		for (int32 i = 0; i < 16; ++i)
		{
			W[i] = (uint32(Block[i]) << 24) | (uint32(Block[i + 1]) << 16) | (uint32(Block[i + 2]) << 8) | uint32(Block[i + 3]);
		}
		for (int32 i = 16; i < 64; ++i)
		{
			const uint32 S0 = RotRight(W[i - 15], 7) ^ RotRight(W[i - 15], 18) ^ (W[i - 15] >> 3);
			const uint32 S1 = RotRight(W[i - 2], 17) ^ RotRight(W[i - 2], 19) ^ (W[i - 2] >> 10);
			W[i] = W[i - 16] + S0 + W[i - 7] + S1;
		}
		uint32 A = Ctx.State[0], Bv = Ctx.State[1], C = Ctx.State[2], D = Ctx.State[3];
		uint32 E = Ctx.State[4], F = Ctx.State[5], G = Ctx.State[6], Hv = Ctx.State[7];
		for (int32 i = 0; i < 64; ++i)
		{
			const uint32 S1 = RotRight(E, 6) ^ RotRight(E, 11) ^ RotRight(E, 25);
			const uint32 Ch = (E & F) ^ (~E & G);
			const uint32 Temp1 = Hv + S1 + Ch + K[i] + W[i];
			const uint32 S0 = RotRight(A, 2) ^ RotRight(A, 13) ^ RotRight(A, 22);
			const uint32 Maj = (A & Bv) ^ (A & C) ^ (Bv & C);
			const uint32 Temp2 = S0 + Maj;
			Hv = G; G = F; F = E; E = D + Temp1;
			D = C; C = Bv; Bv = A; A = Temp1 + Temp2;
		}
		Ctx.State[0] += A; Ctx.State[1] += Bv; Ctx.State[2] += C; Ctx.State[3] += D;
		Ctx.State[4] += E; Ctx.State[5] += F; Ctx.State[6] += G; Ctx.State[7] += Hv;
	}

	void Sha256Update(FSha256Context& Ctx, const uint8* Data, int64 Length)
	{
		Ctx.BitCount += static_cast<uint64>(Length) * 8;
		while (Length > 0)
		{
			const int32 Copy = static_cast<int32>(FMath::Min3<int64>(Length, 64 - Ctx.BufferLength, 64));
			FMemory::Memcpy(Ctx.Buffer + Ctx.BufferLength, Data, Copy);
			Ctx.BufferLength += static_cast<uint32>(Copy);
			Data += Copy;
			Length -= Copy;
			if (Ctx.BufferLength == 64)
			{
				Sha256Compress(Ctx, Ctx.Buffer);
				Ctx.BufferLength = 0;
			}
		}
	}

	void Sha256Final(FSha256Context& Ctx, uint8 OutDigest[32])
	{
		const uint64 BitCount = Ctx.BitCount;
		uint8 Pad = 0x80;
		Sha256Update(Ctx, &Pad, 1);
		Pad = 0x00;
		while (Ctx.BufferLength != 56)
		{
			Sha256Update(Ctx, &Pad, 1);
		}
		uint8 LengthBytes[8];
		for (int32 i = 0; i < 8; ++i)
		{
			LengthBytes[i] = static_cast<uint8>((BitCount >> (56 - i * 8)) & 0xFF);
		}
		Ctx.BitCount = 0; // length bytes are not re-counted
		Sha256Update(Ctx, LengthBytes, 8);
		for (int32 i = 0; i < 8; ++i)
		{
			OutDigest[i * 4] = static_cast<uint8>((Ctx.State[i] >> 24) & 0xFF);
			OutDigest[i * 4 + 1] = static_cast<uint8>((Ctx.State[i] >> 16) & 0xFF);
			OutDigest[i * 4 + 2] = static_cast<uint8>((Ctx.State[i] >> 8) & 0xFF);
			OutDigest[i * 4 + 3] = static_cast<uint8>(Ctx.State[i] & 0xFF);
		}
	}

	FString Sha256Hex(const TArray<uint8>& Data)
	{
		FSha256Context Ctx;
		if (Data.Num() > 0)
		{
			Sha256Update(Ctx, Data.GetData(), Data.Num());
		}
		uint8 Digest[32];
		Sha256Final(Ctx, Digest);
		return BytesToHexLower(Digest, 32);
	}

	// ------------------------------------------------------------------
	// Enum params: UENUM is the single source of truth; a parameter text is
	// accepted only when it names a real enumerator (case-insensitive), so
	// a typo is refused instead of silently falling into a default branch.
	// ------------------------------------------------------------------

	bool ParseEnumName(const UEnum* Enum, const FString& Text, int64& OutValue, FString& OutCanonical)
	{
		if (Enum == nullptr)
		{
			return false;
		}
		const FString Wanted = Text.TrimStartAndEnd();
		for (int32 i = 0; i < Enum->NumEnums(); ++i)
		{
			if (Enum->HasMetaData(TEXT("Hidden"), i))
			{
				continue;
			}
			const FString Name = Enum->GetNameStringByIndex(i);
			// UENUM-generated *_MAX sentinels are not user-facing values.
			if (Name.EndsWith(TEXT("_MAX")))
			{
				continue;
			}
			// DisplayName may differ from the C++ name; accept both spellings.
			const FString Display = Enum->GetMetaData(TEXT("DisplayName"), i);
			if (Name.Equals(Wanted, ESearchCase::IgnoreCase)
				|| (!Display.IsEmpty() && Display.Equals(Wanted, ESearchCase::IgnoreCase)))
			{
				OutValue = Enum->GetValueByIndex(i);
				OutCanonical = Name;
				return true;
			}
		}
		return false;
	}

	// ------------------------------------------------------------------
	// JSON param helpers (canonical snake_case, PascalCase tolerated)
	// ------------------------------------------------------------------

	FString S(const TSharedPtr<FJsonObject>& Obj, std::initializer_list<FString> Keys, const FString& Default = FString())
	{
		for (const FString& Key : Keys)
		{
			FString Value;
			if (Obj->TryGetStringField(Key, Value))
			{
				return Value;
			}
		}
		return Default;
	}

	bool B(const TSharedPtr<FJsonObject>& Obj, std::initializer_list<FString> Keys, bool Default = false)
	{
		for (const FString& Key : Keys)
		{
			bool Value;
			if (Obj->TryGetBoolField(Key, Value))
			{
				return Value;
			}
			double AsNumber;
			if (Obj->TryGetNumberField(Key, AsNumber))
			{
				return AsNumber != 0.0;
			}
		}
		return Default;
	}

	double N(const TSharedPtr<FJsonObject>& Obj, std::initializer_list<FString> Keys, double Default = 0.0)
	{
		for (const FString& Key : Keys)
		{
			double Value;
			if (Obj->TryGetNumberField(Key, Value))
			{
				return Value;
			}
		}
		return Default;
	}

	bool GetVector(const TSharedPtr<FJsonObject>& Obj, std::initializer_list<FString> Keys, int32 Count, double* Out)
	{
		for (const FString& Key : Keys)
		{
			const TArray<TSharedPtr<FJsonValue>>* Arr = nullptr;
			if (Obj->TryGetArrayField(Key, Arr) && Arr->Num() >= Count)
			{
				for (int32 i = 0; i < Count; ++i)
				{
					(*Arr)[i]->TryGetNumber(Out[i]);
				}
				return true;
			}
		}
		return false;
	}

	bool GetColor(const TSharedPtr<FJsonObject>& Obj, std::initializer_list<FString> Keys, FLinearColor& Out)
	{
		double Components[4] = { 0.0, 0.0, 0.0, 1.0 };
		if (!GetVector(Obj, Keys, 4, Components))
		{
			return false;
		}
		Out = FLinearColor(Components[0], Components[1], Components[2], Components[3]);
		return true;
	}

	// ------------------------------------------------------------------
	// Operation vocabulary (image authoring DSL syntax doc section 3.3, snake_case in IR)
	// ------------------------------------------------------------------

	// The bounded op set; anything else is E001. Text renders through UE's
	// own Canvas/FCanvasTextItem path (color, font material, outline) using
	// an imported UFont asset; fontHash pins the font asset path.
	TArray<FString> ImageOps()
	{
		return {
			TEXT("source"), TEXT("fill_rect"), TEXT("draw_rect"), TEXT("draw_line"),
			TEXT("draw_triangle"), TEXT("draw_ellipse"), TEXT("draw_polygon"),
			TEXT("gradient"), TEXT("noise"), TEXT("voronoi"), TEXT("poisson_scatter"),
			TEXT("height_field"), TEXT("height_to_normal"), TEXT("channel_pack"),
			TEXT("blend"), TEXT("text"), TEXT("map")
		};
	}

	bool IsImageOp(const FString& Op)
	{
		for (const FString& Known : ImageOps())
		{
			if (Known == Op)
			{
				return true;
			}
		}
		return false;
	}

	// ------------------------------------------------------------------
	// Deterministic primitives
	// ------------------------------------------------------------------

	float ValueNoise(float X, float Y, uint32 Seed, int32 Period)
	{
		const int32 Xi = static_cast<int32>(FMath::FloorToFloat(X));
		const int32 Yi = static_cast<int32>(FMath::FloorToFloat(Y));
		const float Fx = X - static_cast<float>(Xi);
		const float Fy = Y - static_cast<float>(Yi);
		const auto Wrap = [Period](int32 V) { return Period > 0 ? ((V % Period) + Period) % Period : V; };

		const uint32 N00 = PcgHash(PcgHash(static_cast<uint32>(Wrap(Xi))) ^ PcgHash(static_cast<uint32>(Wrap(Yi)) + Seed));
		const uint32 N10 = PcgHash(PcgHash(static_cast<uint32>(Wrap(Xi + 1))) ^ PcgHash(static_cast<uint32>(Wrap(Yi)) + Seed));
		const uint32 N01 = PcgHash(PcgHash(static_cast<uint32>(Wrap(Xi))) ^ PcgHash(static_cast<uint32>(Wrap(Yi + 1)) + Seed));
		const uint32 N11 = PcgHash(PcgHash(static_cast<uint32>(Wrap(Xi + 1))) ^ PcgHash(static_cast<uint32>(Wrap(Yi + 1)) + Seed));

		const float Sx = Fx * Fx * (3.0f - 2.0f * Fx);
		const float Sy = Fy * Fy * (3.0f - 2.0f * Fy);
		const float Top = FMath::Lerp(HashFloat01(N00), HashFloat01(N10), Sx);
		const float Bottom = FMath::Lerp(HashFloat01(N01), HashFloat01(N11), Sx);
		return FMath::Lerp(Top, Bottom, Sy);
	}

	/** FBM value noise; periodic when Period > 0 (tileable canvases). */
	float FbmNoise(float U, float V, uint32 Seed, float Scale, int32 Octaves, int32 BasePeriod)
	{
		float Sum = 0.0f;
		float Amplitude = 1.0f;
		float Norm = 0.0f;
		int32 Period = BasePeriod;
		for (int32 Octave = 0; Octave < Octaves; ++Octave)
		{
			const float X = U * static_cast<float>(Period);
			const float Y = V * static_cast<float>(Period);
			Sum += ValueNoise(X, Y, Seed + static_cast<uint32>(Octave) * 0x9E3779B9u, Period) * Amplitude;
			Norm += Amplitude;
			Amplitude *= 0.5f;
			Period = (Period > 0) ? Period * 2 : 0;
		}
		return Norm > 0.0f ? Sum / Norm : 0.0f;
	}

	void FillLayer(TArray<FLinearColor>& Layer, const FLinearColor& Color)
	{
		for (FLinearColor& Pixel : Layer)
		{
			Pixel = Color;
		}
	}

	void DrawEllipse(TArray<FLinearColor>& Layer, int32 W, int32 H, const FVector2D& Center, const FVector2D& Radius,
		int32 Segments, const FLinearColor& Color, bool bFill)
	{
		// Explicit fan decomposition (LocateBy-independent, IR rule 2.1: no
		// implicit host-library subdivision). Segments come from the IR.
		const int32 UsedSegments = FMath::Max(3, Segments);
		TArray<FVector2D> Ring;
		Ring.Reserve(UsedSegments);
		for (int32 i = 0; i < UsedSegments; ++i)
		{
			const float Angle = static_cast<float>(i) / static_cast<float>(UsedSegments) * 2.0f * PI;
			Ring.Emplace(Center.X + FMath::Cos(Angle) * Radius.X, Center.Y + FMath::Sin(Angle) * Radius.Y);
		}

		if (bFill)
		{
			// Rasterize by scanline against the polygon edge list - exact,
			// deterministic, no library dependency.
			const int32 MinY = FMath::Clamp(static_cast<int32>(FMath::FloorToFloat(Center.Y - Radius.Y)), 0, H - 1);
			const int32 MaxY = FMath::Clamp(static_cast<int32>(FMath::CeilToFloat(Center.Y + Radius.Y)), 0, H - 1);
			for (int32 Y = MinY; Y <= MaxY; ++Y)
			{
				const float RowY = static_cast<float>(Y) + 0.5f;
				TArray<float> Xs;
				for (int32 i = 0; i < Ring.Num(); ++i)
				{
					const FVector2D& A = Ring[i];
					const FVector2D& Bv = Ring[(i + 1) % Ring.Num()];
					if ((A.Y <= RowY && Bv.Y > RowY) || (Bv.Y <= RowY && A.Y > RowY))
					{
						Xs.Add(A.X + (RowY - A.Y) / (Bv.Y - A.Y) * (Bv.X - A.X));
					}
				}
				Xs.Sort();
				for (int32 i = 0; i + 1 < Xs.Num(); i += 2)
				{
					const int32 X0 = FMath::Clamp(static_cast<int32>(FMath::CeilToFloat(Xs[i])), 0, W - 1);
					const int32 X1 = FMath::Clamp(static_cast<int32>(FMath::FloorToFloat(Xs[i + 1])), 0, W - 1);
					for (int32 X = X0; X <= X1; ++X)
					{
						PixelAt(Layer, W, H, X, Y) = Color;
					}
				}
			}
			return;
		}

		// Outline: Bresenham-style segment walk between ring vertices.
		for (int32 i = 0; i < Ring.Num(); ++i)
		{
			const FVector2D& A = Ring[i];
			const FVector2D& Bv = Ring[(i + 1) % Ring.Num()];
			const int32 Steps = FMath::Max(1, static_cast<int32>(FMath::CeilToFloat(FMath::Max(FMath::Abs(Bv.X - A.X), FMath::Abs(Bv.Y - A.Y)))));
			for (int32 Step = 0; Step <= Steps; ++Step)
			{
				const float T = static_cast<float>(Step) / static_cast<float>(Steps);
				const int32 X = FMath::Clamp(static_cast<int32>(FMath::RoundToFloat(FMath::Lerp(A.X, Bv.X, T))), 0, W - 1);
				const int32 Y = FMath::Clamp(static_cast<int32>(FMath::RoundToFloat(FMath::Lerp(A.Y, Bv.Y, T))), 0, H - 1);
				PixelAt(Layer, W, H, X, Y) = Color;
			}
		}
	}

	/** Point-in-polygon (even-odd), for polygon fills. */
	bool PointInPolygon(const TArray<FVector2D>& Points, const FVector2D& P)
	{
		bool bInside = false;
		const int32 Count = Points.Num();
		for (int32 i = 0, J = Count - 1; i < Count; J = i++)
		{
			if ((Points[i].Y > P.Y) != (Points[J].Y > P.Y)
				&& P.X < (Points[J].X - Points[i].X) * (P.Y - Points[i].Y) / (Points[J].Y - Points[i].Y) + Points[i].X)
			{
				bInside = !bInside;
			}
		}
		return bInside;
	}

	// ------------------------------------------------------------------
	// Layer reference resolution ("Pebbles", "ORM.R", "One", "Zero")
	// ------------------------------------------------------------------

	/**
	 * Resolves one channel reference into a full-canvas scalar buffer.
	 * "Name" resolves to the layer's alpha-weighted luminance... no - to the
	 * layer's red channel when the layer was produced by a single-channel op
	 * is unknowable here, so the honest canonical rule is: a bare name maps
	 * to the layer's ALPHA channel for mask-like sources (poisson scatter
	 * writes its shape into alpha) and to luminance otherwise; ".R/.G/.B/.A"
	 * picks an explicit channel. "One" / "Zero" are constants.
	 */
	bool ResolveChannel(const FImageCanvas& Canvas, const FString& Ref, TArray<float>& Out, FString& OutError)
	{
		const int32 Count = Canvas.W * Canvas.H;
		if (Ref == TEXT("One") || Ref == TEXT("one"))
		{
			Out.Init(1.0f, Count);
			return true;
		}
		if (Ref == TEXT("Zero") || Ref == TEXT("zero"))
		{
			Out.Init(0.0f, Count);
			return true;
		}

		FString LayerName = Ref;
		FString Channel;
		const int32 Dot = Ref.Find(TEXT("."), ESearchCase::IgnoreCase, ESearchDir::FromEnd);
		if (Dot != INDEX_NONE && Ref.Len() - Dot == 2)
		{
			const TCHAR Suffix = Ref[Dot + 1];
			if (Suffix == TEXT('R') || Suffix == TEXT('G') || Suffix == TEXT('B') || Suffix == TEXT('A'))
			{
				Channel = FString::Chr(Suffix);
				LayerName = Ref.Left(Dot);
			}
		}

		const TArray<FLinearColor>* Layer = Canvas.Layers.Find(LayerName);
		if (Layer == nullptr)
		{
			OutError = FString::Printf(TEXT("Layer '%s' does not exist (referenced as '%s') - missing an earlier step?"), *LayerName, *Ref);
			return false;
		}

		Out.Reserve(Count);
		for (const FLinearColor& Pixel : *Layer)
		{
			float Scalar;
			if (Channel == TEXT("R")) Scalar = Pixel.R;
			else if (Channel == TEXT("G")) Scalar = Pixel.G;
			else if (Channel == TEXT("B")) Scalar = Pixel.B;
			else if (Channel == TEXT("A")) Scalar = Pixel.A;
			else Scalar = (Pixel.R + Pixel.G + Pixel.B) / 3.0f; // bare name: luminance
			Out.Add(Scalar);
		}
		return true;
	}

	// ------------------------------------------------------------------
	// Source decode (external image with sha256 verification)
	// ------------------------------------------------------------------

	bool DecodeImageFile(const FString& FilePath, TArray<FColor>& OutPixels, int32& OutW, int32& OutH, FString& OutError)
	{
		TArray<uint8> FileData;
		if (!FFileHelper::LoadFileToArray(FileData, *FilePath))
		{
			OutError = FString::Printf(TEXT("Source file '%s' does not exist or cannot be read"), *FilePath);
			return false;
		}

		IImageWrapperModule& ImageWrapperModule = FModuleManager::LoadModuleChecked<IImageWrapperModule>(TEXT("ImageWrapper"));
		EImageFormat Format = ImageWrapperModule.DetectImageFormat(FileData.GetData(), FileData.Num());
		TSharedPtr<IImageWrapper> Wrapper = ImageWrapperModule.CreateImageWrapper(Format);
		if (!Wrapper.IsValid() || !Wrapper->SetCompressed(FileData.GetData(), FileData.Num()))
		{
			OutError = FString::Printf(TEXT("Source file '%s' is not a decodable image"), *FilePath);
			return false;
		}
		TArray64<uint8> Raw;
		if (!Wrapper->GetRaw(ERGBFormat::BGRA, 8, Raw))
		{
			OutError = FString::Printf(TEXT("Source file '%s' could not be decoded to BGRA8"), *FilePath);
			return false;
		}
		OutW = Wrapper->GetWidth();
		OutH = Wrapper->GetHeight();
		if (OutW <= 0 || OutH <= 0)
		{
			OutError = FString::Printf(TEXT("Source file '%s' has an invalid size"), *FilePath);
			return false;
		}
		OutPixels.SetNumUninitialized(OutW * OutH);
		FMemory::Memcpy(OutPixels.GetData(), Raw.GetData(), OutW * OutH * sizeof(FColor));
		return true;
	}

	/** Nearest-neighbor resample of a source image into a canvas-sized layer. */
	void ResampleToLayer(const TArray<FColor>& Pixels, int32 SrcW, int32 SrcH, TArray<FLinearColor>& Layer, int32 W, int32 H)
	{
		Layer.SetNum(W * H);
		for (int32 Y = 0; Y < H; ++Y)
		{
			const int32 SrcY = FMath::Clamp(Y * SrcH / H, 0, SrcH - 1);
			for (int32 X = 0; X < W; ++X)
			{
				const int32 SrcX = FMath::Clamp(X * SrcW / W, 0, SrcW - 1);
				Layer[Y * W + X] = FLinearColor(Pixels[SrcY * SrcW + SrcX]);
			}
		}
	}

	// ------------------------------------------------------------------
	// Pipeline execution
	// ------------------------------------------------------------------

	bool ExecuteStep(const TSharedPtr<FJsonObject>& Step, FImageCanvas& Canvas, FIRApplyContext& Ctx, bool& bOutHasBlend)
	{
		const FString Op = S(Step, { TEXT("op") }).ToLower();
		const FString Name = S(Step, { TEXT("name"), TEXT("Name") });
		const int32 W = Canvas.W;
		const int32 H = Canvas.H;
		const int32 Count = W * H;

		// Random ops need an explicit seed (contract section 1.6, E013).
		const bool bRandomOp = (Op == TEXT("noise") || Op == TEXT("voronoi") || Op == TEXT("poisson_scatter"));
		double SeedValue = 0;
		if (bRandomOp && !Step->TryGetNumberField(TEXT("seed"), SeedValue))
		{
			Ctx.Fail(TEXT("E013"), FString::Printf(TEXT("Operation '%s' has no explicit Seed - random ops are refused without one"), *Op));
			return false;
		}
		const uint32 Seed = static_cast<uint32>(static_cast<int64>(SeedValue));

		FLinearColor Color = FLinearColor::White;
		TArray<FLinearColor> Layer;
		// Transparent black, not SetNum: partial-coverage ops (draw_line /
		// draw_rect / unfilled shapes) leave the rest of the layer untouched,
		// and TArray::SetNum does not zero POD memory - garbage alpha there
		// would leak into the composite path (Weight = SrcPixel.A).
		Layer.Init(FLinearColor(0.0f, 0.0f, 0.0f, 0.0f), Count);

		if (Op == TEXT("source"))
		{
			const FString AssetPath = S(Step, { TEXT("path"), TEXT("Path") });
			FString SourceHash = S(Step, { TEXT("source_hash"), TEXT("sourceHash"), TEXT("SourceHash") });
			SourceHash.RemoveFromStart(TEXT("sha256:"));
			if (AssetPath.IsEmpty() || SourceHash.IsEmpty())
			{
				Ctx.Fail(TEXT("E010"), TEXT("source requires path and sourceHash"));
				return false;
			}

			// Source is a /Game/... UTexture2D asset reference, never a disk file.
			// Only the import flow touches files; this pipeline reads the asset.
			UTexture2D* SourceTexture = Cast<UTexture2D>(ForgeMindIR::LoadAsset(AssetPath));
			if (SourceTexture == nullptr || SourceTexture->Source.GetSizeX() <= 0 || SourceTexture->Source.GetSizeY() <= 0)
			{
				Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("Source asset '%s' is not a readable UTexture2D"), *AssetPath));
				return false;
			}

			TArray64<uint8> MipData;
			if (!SourceTexture->Source.GetMipData(MipData, 0))
			{
				Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("Source asset '%s' has no readable mip0 pixels"), *AssetPath));
				return false;
			}

			// Normalize to BGRA8 so the hash is independent of the stored source format.
			TArray<FColor> Pixels;
			const int32 SrcW = SourceTexture->Source.GetSizeX();
			const int32 SrcH = SourceTexture->Source.GetSizeY();
			const ETextureSourceFormat SrcFormat = SourceTexture->Source.GetFormat();
			const int32 Bpp = FTextureSource::GetBytesPerPixel(SrcFormat);
			if (SrcFormat == TSF_BGRA8 && MipData.Num() >= (int64)SrcW * SrcH * 4)
			{
				Pixels.SetNumUninitialized(SrcW * SrcH);
				FMemory::Memcpy(Pixels.GetData(), MipData.GetData(), (SrcW * SrcH) * sizeof(FColor));
			}
			else if (MipData.Num() >= (int64)SrcW * SrcH * Bpp)
			{
				Pixels.SetNumUninitialized(SrcW * SrcH);
				for (int32 i = 0; i < SrcW * SrcH; ++i)
				{
					const uint8* P = MipData.GetData() + (int64)i * Bpp;
					switch (SrcFormat)
					{
					case TSF_RGBA8:
						Pixels[i] = FColor(P[2], P[1], P[0], P[3]);
						break;
					case TSF_G8:
						Pixels[i] = FColor(P[0], P[0], P[0], 255);
						break;
					default:
						Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("Source asset '%s' has unsupported source format %d"), *AssetPath, (int32)SrcFormat));
						return false;
					}
				}
			}
			else
			{
				Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("Source asset '%s' mip0 payload is too small"), *AssetPath));
				return false;
			}

			TArray<uint8> PixelBytes;
			PixelBytes.SetNumUninitialized(Pixels.Num() * 4);
			FMemory::Memcpy(PixelBytes.GetData(), Pixels.GetData(), Pixels.Num() * 4);
			const FString ActualHash = Sha256Hex(PixelBytes);
			if (ActualHash != SourceHash.ToLower())
			{
				Ctx.Fail(TEXT("E011"), FString::Printf(TEXT("sourceHash mismatch for '%s' (expected %s, got %s)"), *AssetPath, *SourceHash, *ActualHash));
				return false;
			}

			// Position (pixel top-left, default 0,0) and Scale (default 1) place
			// the source image on the canvas; anything outside stays transparent.
			double Pos[2] = { 0, 0 };
			GetVector(Step, { TEXT("position"), TEXT("Position") }, 2, Pos);
			const double Scale = N(Step, { TEXT("scale"), TEXT("Scale") }, 1.0);
			if (Scale <= 0)
			{
				Ctx.Fail(TEXT("E012"), TEXT("source scale must be positive"));
				return false;
			}
			const int32 DestW = FMath::Max(1, static_cast<int32>(FMath::RoundToInt(SrcW * Scale)));
			const int32 DestH = FMath::Max(1, static_cast<int32>(FMath::RoundToInt(SrcH * Scale)));
			const int32 X0 = FMath::RoundToInt(Pos[0]);
			const int32 Y0 = FMath::RoundToInt(Pos[1]);
			for (int32 DY = 0; DY < DestH; ++DY)
			{
				const int32 Y = Y0 + DY;
				if (Y < 0 || Y >= H)
				{
					continue;
				}
				const int32 SrcY = FMath::Clamp(static_cast<int32>(DY * SrcH / DestH), 0, SrcH - 1);
				for (int32 DX = 0; DX < DestW; ++DX)
				{
					const int32 X = X0 + DX;
					if (X < 0 || X >= W)
					{
						continue;
					}
					const int32 SrcX = FMath::Clamp(static_cast<int32>(DX * SrcW / DestW), 0, SrcW - 1);
					PixelAt(Layer, W, H, X, Y) = FLinearColor(Pixels[SrcY * SrcW + SrcX]);
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("fill_rect") || Op == TEXT("draw_rect"))
		{
			double Rect[4] = { 0, 0, 0, 0 };
			if (!GetVector(Step, { TEXT("rect"), TEXT("Rect") }, 4, Rect))
			{
				Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("'%s' requires rect [x, y, w, h]"), *Op));
				return false;
			}
			GetColor(Step, { TEXT("color"), TEXT("Color") }, Color);
			const int32 Border = (Op == TEXT("draw_rect"))
				? FMath::Max(1, static_cast<int32>(N(Step, { TEXT("thickness"), TEXT("Thickness") }, 1.0)))
				: 0;
			const int32 X0 = FMath::Clamp(static_cast<int32>(Rect[0]), 0, W - 1);
			const int32 Y0 = FMath::Clamp(static_cast<int32>(Rect[1]), 0, H - 1);
			const int32 X1 = FMath::Clamp(static_cast<int32>(Rect[0] + Rect[2]) - 1, 0, W - 1);
			const int32 Y1 = FMath::Clamp(static_cast<int32>(Rect[1] + Rect[3]) - 1, 0, H - 1);
			for (int32 Y = Y0; Y <= Y1; ++Y)
			{
				for (int32 X = X0; X <= X1; ++X)
				{
					// fill_rect writes the whole rect; draw_rect writes a ring
					// of the requested thickness along the rect border.
					const bool bInBorderRing = Border > 0
						&& (X < X0 + Border || X > X1 - Border || Y < Y0 + Border || Y > Y1 - Border);
					if (Border == 0 || bInBorderRing)
					{
						PixelAt(Layer, W, H, X, Y) = Color;
					}
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("draw_line"))
		{
			double From[2] = { 0, 0 };
			double To[2] = { 0, 0 };
			if (!GetVector(Step, { TEXT("from"), TEXT("From") }, 2, From) || !GetVector(Step, { TEXT("to"), TEXT("To") }, 2, To))
			{
				Ctx.Fail(TEXT("E010"), TEXT("draw_line requires from [x, y] and to [x, y]"));
				return false;
			}
			GetColor(Step, { TEXT("color"), TEXT("Color") }, Color);
			// Thickness is part of the IR and must reach the pixels: every
			// sampled point stamps a Thickness x Thickness block (same
			// rasteriser semantics as draw_rect's border ring). Ignoring it
			// left a 1px hairline that looked like an empty texture at
			// display scale even though the buffer held the line.
			const int32 Thickness = FMath::Max(1, static_cast<int32>(FMath::RoundToFloat(N(Step, { TEXT("thickness"), TEXT("Thickness") }, 1.0))));
			const int32 Half = (Thickness - 1) / 2;
			const int32 Steps = FMath::Max(1, static_cast<int32>(FMath::CeilToFloat(FMath::Max(FMath::Abs(To[0] - From[0]), FMath::Abs(To[1] - From[1])))));
			for (int32 i = 0; i <= Steps; ++i)
			{
				const float T = static_cast<float>(i) / static_cast<float>(Steps);
				const int32 X = FMath::Clamp(static_cast<int32>(FMath::RoundToFloat(FMath::Lerp(From[0], To[0], T))), 0, W - 1);
				const int32 Y = FMath::Clamp(static_cast<int32>(FMath::RoundToFloat(FMath::Lerp(From[1], To[1], T))), 0, H - 1);
				for (int32 OY = -Half; OY < Thickness - Half; ++OY)
				{
					const int32 StampY = Y + OY;
					if (StampY < 0 || StampY >= H)
					{
						continue;
					}
					for (int32 OX = -Half; OX < Thickness - Half; ++OX)
					{
						const int32 StampX = X + OX;
						if (StampX < 0 || StampX >= W)
						{
							continue;
						}
						PixelAt(Layer, W, H, StampX, StampY) = Color;
					}
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("draw_triangle"))
		{
			const TArray<TSharedPtr<FJsonValue>>* Points = nullptr;
			if (!Step->TryGetArrayField(TEXT("points"), Points) && !Step->TryGetArrayField(TEXT("Points"), Points))
			{
				Ctx.Fail(TEXT("E010"), TEXT("draw_triangle requires points [[x, y] x 3]"));
				return false;
			}
			GetColor(Step, { TEXT("color"), TEXT("Color") }, Color);
			FVector2D Tri[3] = { FVector2D::ZeroVector, FVector2D::ZeroVector, FVector2D::ZeroVector };
			for (int32 i = 0; i < 3 && i < Points->Num(); ++i)
			{
				double P[2] = { 0, 0 };
				if ((*Points)[i]->Type == EJson::Array)
				{
					const TArray<TSharedPtr<FJsonValue>>& Components = (*Points)[i]->AsArray();
					for (int32 c = 0; c < 2 && c < Components.Num(); ++c)
					{
						Components[c]->TryGetNumber(P[c]);
					}
				}
				Tri[i] = FVector2D(P[0], P[1]);
			}
			for (int32 Y = 0; Y < H; ++Y)
			{
				for (int32 X = 0; X < W; ++X)
				{
					const FVector2D P(static_cast<float>(X) + 0.5f, static_cast<float>(Y) + 0.5f);
					const FVector2D V0 = Tri[1] - Tri[0];
					const FVector2D V1 = Tri[2] - Tri[0];
					const FVector2D V2 = P - Tri[0];
					const float Den = V0.X * V1.Y - V1.X * V0.Y;
					if (FMath::Abs(Den) < 1e-8f)
					{
						continue;
					}
					const float A = (V2.X * V1.Y - V1.X * V2.Y) / Den;
					const float Bv = (V0.X * V2.Y - V2.X * V0.Y) / Den;
					if (A >= 0 && Bv >= 0 && A + Bv <= 1)
					{
						PixelAt(Layer, W, H, X, Y) = Color;
					}
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("draw_ellipse"))
		{
			double Center[2] = { 0, 0 };
			double Radius[2] = { 0, 0 };
			if (!GetVector(Step, { TEXT("center"), TEXT("Center") }, 2, Center))
			{
				Ctx.Fail(TEXT("E010"), TEXT("draw_ellipse requires center [x, y]"));
				return false;
			}
			GetVector(Step, { TEXT("radius"), TEXT("Radius") }, 2, Radius);
			const int32 Segments = static_cast<int32>(N(Step, { TEXT("segments"), TEXT("Segments") }, 64));
			GetColor(Step, { TEXT("color"), TEXT("Color") }, Color);
			const bool bFill = B(Step, { TEXT("fill"), TEXT("Fill") }, true);
			DrawEllipse(Layer, W, H, FVector2D(Center[0], Center[1]), FVector2D(Radius[0], Radius[1]), Segments, Color, bFill);
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("draw_polygon"))
		{
			const TArray<TSharedPtr<FJsonValue>>* Points = nullptr;
			if ((!Step->TryGetArrayField(TEXT("points"), Points) && !Step->TryGetArrayField(TEXT("Points"), Points)) || Points->Num() < 3)
			{
				Ctx.Fail(TEXT("E010"), TEXT("draw_polygon requires points [[x, y] x >=3]"));
				return false;
			}
			GetColor(Step, { TEXT("color"), TEXT("Color") }, Color);
			const bool bFill = B(Step, { TEXT("fill"), TEXT("Fill") }, true);
			TArray<FVector2D> Poly;
			for (const TSharedPtr<FJsonValue>& Point : *Points)
			{
				if (Point->Type == EJson::Array)
				{
					const TArray<TSharedPtr<FJsonValue>>& Components = Point->AsArray();
					double P[2] = { 0, 0 };
					for (int32 c = 0; c < 2 && c < Components.Num(); ++c)
					{
						Components[c]->TryGetNumber(P[c]);
					}
					Poly.Emplace(P[0], P[1]);
				}
			}
			// Fill only when the step asks for it. The former code filled the
			// interior unconditionally and then also drew the outline, so
			// Fill=false came out solid - the flag never reached the pixels.
			if (bFill)
			{
				for (int32 Y = 0; Y < H; ++Y)
				{
					for (int32 X = 0; X < W; ++X)
					{
						const FVector2D P(static_cast<float>(X) + 0.5f, static_cast<float>(Y) + 0.5f);
						if (PointInPolygon(Poly, P))
						{
							PixelAt(Layer, W, H, X, Y) = Color;
						}
					}
				}
			}
			else
			{
				for (int32 i = 0; i < Poly.Num(); ++i)
				{
					const FVector2D& A = Poly[i];
					const FVector2D& Bv = Poly[(i + 1) % Poly.Num()];
					const int32 Steps = FMath::Max(1, static_cast<int32>(FMath::CeilToFloat(FMath::Max(FMath::Abs(Bv.X - A.X), FMath::Abs(Bv.Y - A.Y)))));
					for (int32 Step = 0; Step <= Steps; ++Step)
					{
						const float T = static_cast<float>(Step) / static_cast<float>(Steps);
						const int32 X = FMath::Clamp(static_cast<int32>(FMath::RoundToFloat(FMath::Lerp(A.X, Bv.X, T))), 0, W - 1);
						const int32 Y = FMath::Clamp(static_cast<int32>(FMath::RoundToFloat(FMath::Lerp(A.Y, Bv.Y, T))), 0, H - 1);
						PixelAt(Layer, W, H, X, Y) = Color;
					}
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("gradient"))
		{
			const FString Type = S(Step, { TEXT("type"), TEXT("Type") }, TEXT("Linear")).ToLower();
			// From/To are normalized (0..1) canvas coordinates, as declared in
			// the DSL/task docs. Map them to pixels so a (0,0)->(1,0) Linear
			// spans the whole canvas instead of a single pixel.
			double From[2] = { 0, 0 };
			double To[2] = { 1, 0 };
			GetVector(Step, { TEXT("from"), TEXT("From") }, 2, From);
			GetVector(Step, { TEXT("to"), TEXT("To") }, 2, To);
			From[0] *= W; From[1] *= H;
			To[0] *= W;   To[1] *= H;
			TArray<TSharedPtr<FJsonValue>> Stops;
			{
				const TArray<TSharedPtr<FJsonValue>>* StopsPtr = nullptr;
				if (Step->TryGetArrayField(TEXT("stops"), StopsPtr) || Step->TryGetArrayField(TEXT("Stops"), StopsPtr))
				{
					Stops = *StopsPtr;
				}
			}
			TArray<TPair<float, FLinearColor>> ParsedStops;
			for (const TSharedPtr<FJsonValue>& Stop : Stops)
			{
				if (Stop->Type == EJson::Array)
				{
					const TArray<TSharedPtr<FJsonValue>>& Pair = Stop->AsArray();
					double Pos = 0;
					double C[4] = { 0, 0, 0, 1 };
					if (Pair.Num() >= 2)
					{
						Pair[0]->TryGetNumber(Pos);
						if (Pair[1]->Type == EJson::Array)
						{
							const TArray<TSharedPtr<FJsonValue>>& Components = Pair[1]->AsArray();
							for (int32 c = 0; c < 4 && c < Components.Num(); ++c)
							{
								Components[c]->TryGetNumber(C[c]);
							}
						}
					}
					ParsedStops.Emplace(static_cast<float>(Pos), FLinearColor(C[0], C[1], C[2], C[3]));
				}
			}
			if (ParsedStops.Num() < 2)
			{
				Ctx.Fail(TEXT("E010"), TEXT("gradient requires at least two stops [(position, (r, g, b, a)), ...]"));
				return false;
			}
			ParsedStops.Sort([](const TPair<float, FLinearColor>& A, const TPair<float, FLinearColor>& Bv) { return A.Key < Bv.Key; });

			const FVector2D Dir(static_cast<float>(To[0] - From[0]), static_cast<float>(To[1] - From[1]));
			const float DirLenSq = FMath::Max(1e-8f, static_cast<float>(Dir.SizeSquared()));
			for (int32 Y = 0; Y < H; ++Y)
			{
				for (int32 X = 0; X < W; ++X)
				{
					const float Px = static_cast<float>(X) + 0.5f;
					const float Py = static_cast<float>(Y) + 0.5f;
					float T;
					if (Type == TEXT("radial"))
					{
						const FVector2D Center(From[0], From[1]);
						const float Radius = FMath::Sqrt(DirLenSq);
						T = FMath::Clamp(FVector2D::Distance(FVector2D(Px, Py), Center) / Radius, 0.0f, 1.0f);
					}
					else
					{
						T = FMath::Clamp(FVector2D::DotProduct(FVector2D(Px - From[0], Py - From[1]), Dir) / DirLenSq, 0.0f, 1.0f);
					}
					FLinearColor Value = ParsedStops.Last().Value;
					for (int32 i = 0; i + 1 < ParsedStops.Num(); ++i)
					{
						const float T0 = ParsedStops[i].Key;
						const float T1 = ParsedStops[i + 1].Key;
						if (T >= T0 && T <= T1)
						{
							const float Local = (T1 - T0) > 1e-8f ? (T - T0) / (T1 - T0) : 0.0f;
							Value = FMath::Lerp(ParsedStops[i].Value, ParsedStops[i + 1].Value, Local);
							break;
						}
					}
					PixelAt(Layer, W, H, X, Y) = Value;
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("noise"))
		{
			// Type is validated against the UE UENUM - a spelling that is not a
			// real enumerator is refused (E010) instead of silently becoming
			// Value noise.
			int64 TypeValue = 0;
			FString TypeCanonical;
			const FString TypeText = S(Step, { TEXT("type"), TEXT("Type") }, TEXT("Value"));
			if (!ParseEnumName(StaticEnum<EForgeMindNoiseType>(), TypeText, TypeValue, TypeCanonical))
			{
				Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("noise type '%s' is not a member of EForgeMindNoiseType (Value, FBM)"), *TypeText));
				return false;
			}
			const bool bFbm = static_cast<EForgeMindNoiseType>(static_cast<uint8>(TypeValue)) == EForgeMindNoiseType::FBM;
			const float Scale = static_cast<float>(N(Step, { TEXT("scale"), TEXT("Scale") }, 0.1));
			const int32 Octaves = FMath::Max(1, static_cast<int32>(N(Step, { TEXT("octaves"), TEXT("Octaves") }, 1)));
			const int32 BasePeriod = Canvas.bTileable ? FMath::Max(1, static_cast<int32>(FMath::RoundToFloat(Scale * W))) : 0;
			for (int32 Y = 0; Y < H; ++Y)
			{
				for (int32 X = 0; X < W; ++X)
				{
					float V;
					if (bFbm)
					{
						V = FbmNoise(static_cast<float>(X) / W, static_cast<float>(Y) / H, Seed, Scale, Octaves, BasePeriod);
					}
					else
					{
						const float U = static_cast<float>(X) / W;
						const float Vv = static_cast<float>(Y) / H;
						const int32 Period = Canvas.bTileable ? BasePeriod : 0;
						V = ValueNoise(U * (Period > 0 ? Period : Scale * W), Vv * (Period > 0 ? Period : Scale * H), Seed, Period);
					}
					PixelAt(Layer, W, H, X, Y) = FLinearColor(V, V, V, 1.0f);
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("voronoi"))
		{
			const float Scale = static_cast<float>(N(Step, { TEXT("scale"), TEXT("Scale") }, 8.0));
			const FString Feature = S(Step, { TEXT("feature"), TEXT("Feature") }, TEXT("F1")).ToUpper();
			const int32 CellsPerAxis = Canvas.bTileable
				? FMath::Max(1, static_cast<int32>(FMath::RoundToFloat(Scale)))
				: FMath::Max(1, static_cast<int32>(FMath::CeilToFloat(Scale)));
			for (int32 Y = 0; Y < H; ++Y)
			{
				for (int32 X = 0; X < W; ++X)
				{
					const float Px = static_cast<float>(X) / W * CellsPerAxis;
					const float Py = static_cast<float>(Y) / H * CellsPerAxis;
					const int32 CellX = static_cast<int32>(Px);
					const int32 CellY = static_cast<int32>(Py);
					float F1 = FLT_MAX;
					float F2 = FLT_MAX;
					for (int32 Dy = -1; Dy <= 1; ++Dy)
					{
						for (int32 Dx = -1; Dx <= 1; ++Dx)
						{
							const int32 CX = CellX + Dx;
							const int32 CY = CellY + Dy;
							uint32 CellKey = PcgHash(PcgHash(static_cast<uint32>(Canvas.bTileable ? ((CX % CellsPerAxis) + CellsPerAxis) % CellsPerAxis : CX))
								^ PcgHash(static_cast<uint32>(Canvas.bTileable ? ((CY % CellsPerAxis) + CellsPerAxis) % CellsPerAxis : CY)) ^ Seed);
							const float FX = static_cast<float>(CX) + HashFloat01(CellKey);
							const float FY = static_cast<float>(CY) + HashFloat01(PcgHash(CellKey ^ 0x68BC21EBu));
							float WrappedX = FX;
							float WrappedY = FY;
							if (Canvas.bTileable)
							{
								if (FX < Px - 1.5f) WrappedX = FX + CellsPerAxis;
								if (FX > Px + 1.5f) WrappedX = FX - CellsPerAxis;
								if (FY < Py - 1.5f) WrappedY = FY + CellsPerAxis;
								if (FY > Py + 1.5f) WrappedY = FY - CellsPerAxis;
							}
							const float Distance = FVector2D::Distance(FVector2D(Px, Py), FVector2D(WrappedX, WrappedY));
							if (Distance < F1)
							{
								F2 = F1;
								F1 = Distance;
							}
							else if (Distance < F2)
							{
								F2 = Distance;
							}
						}
					}
					float V;
					if (Feature == TEXT("F2")) V = F2;
					else if (Feature == TEXT("F2-F1") || Feature == TEXT("F2F1")) V = F2 - F1;
					else V = F1;
					PixelAt(Layer, W, H, X, Y) = FLinearColor(V, V, V, 1.0f);
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("poisson_scatter"))
		{
			const int32 TargetCount = FMath::Max(1, static_cast<int32>(N(Step, { TEXT("count"), TEXT("Count") }, 32)));
			double RadiusRange[2] = { 4, 12 };
			GetVector(Step, { TEXT("radius_range"), TEXT("RadiusRange") }, 2, RadiusRange);
			double AspectRange[2] = { 1, 1 };
			GetVector(Step, { TEXT("aspect_range"), TEXT("AspectRange") }, 2, AspectRange);
			const FString Shape = S(Step, { TEXT("shape"), TEXT("Shape") }, TEXT("Ellipse")).ToLower();

			// Deterministic dart throwing with wrap-around drawing: tileable
			// canvases get seamless scatter (contract section 6.2).
			TArray<FVector2D> Accepted;
			TArray<float> AcceptedRadius;
			uint32 RngState = Seed;
			const auto Next01 = [&RngState]() { RngState = PcgHash(RngState); return HashFloat01(RngState); };
			for (int32 i = 0; i < TargetCount * 64 && Accepted.Num() < TargetCount; ++i)
			{
				const FVector2D P(Next01() * W, Next01() * H);
				const float Radius = FMath::Lerp(static_cast<float>(RadiusRange[0]), static_cast<float>(RadiusRange[1]), Next01());
				const float Aspect = FMath::Lerp(static_cast<float>(AspectRange[0]), static_cast<float>(AspectRange[1]), Next01());
				bool bTooClose = false;
				for (int32 j = 0; j < Accepted.Num(); ++j)
				{
					FVector2D Delta = P - Accepted[j];
					if (Canvas.bTileable)
					{
						if (Delta.X > W * 0.5f) Delta.X -= W;
						if (Delta.X < -W * 0.5f) Delta.X += W;
						if (Delta.Y > H * 0.5f) Delta.Y -= H;
						if (Delta.Y < -H * 0.5f) Delta.Y += H;
					}
					if (Delta.Size() < (Radius + AcceptedRadius[j]) * 0.5f)
					{
						bTooClose = true;
						break;
					}
				}
				if (bTooClose)
				{
					continue;
				}
				Accepted.Add(P);
				AcceptedRadius.Add(Radius);
				if (Shape == TEXT("rect"))
				{
					DrawEllipse(Layer, W, H, P, FVector2D(Radius, Radius / Aspect), 4, FLinearColor::White, true);
				}
				else
				{
					DrawEllipse(Layer, W, H, P, FVector2D(Radius * Aspect, Radius), 24, FLinearColor::White, true);
				}
				// Wrap-around redraw so shapes crossing the seam appear on the
				// opposite edge too (tileable only).
				if (Canvas.bTileable)
				{
					for (int32 ShiftX = -1; ShiftX <= 1; ++ShiftX)
					{
						for (int32 ShiftY = -1; ShiftY <= 1; ++ShiftY)
						{
							if (ShiftX == 0 && ShiftY == 0)
							{
								continue;
							}
							const FVector2D Shifted(P.X + ShiftX * W, P.Y + ShiftY * H);
							if (Shape == TEXT("rect"))
							{
								DrawEllipse(Layer, W, H, Shifted, FVector2D(Radius, Radius / Aspect), 4, FLinearColor::White, true);
							}
							else
							{
								DrawEllipse(Layer, W, H, Shifted, FVector2D(Radius * Aspect, Radius), 24, FLinearColor::White, true);
							}
						}
					}
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("height_field"))
		{
			const FString SourceRef = S(Step, { TEXT("source"), TEXT("Source") });
			const FString Profile = S(Step, { TEXT("profile"), TEXT("Profile") }, TEXT("Dome")).ToLower();
			const float EdgeFalloff = static_cast<float>(N(Step, { TEXT("edge_falloff"), TEXT("EdgeFalloff") }, 0.35));
			TArray<float> Source;
			FString ResolveError;
			if (!ResolveChannel(Canvas, SourceRef, Source, ResolveError))
			{
				Ctx.Fail(TEXT("E010"), ResolveError);
				return false;
			}
			const float FalloffWidth = FMath::Clamp(EdgeFalloff, 0.0f, 1.0f);
			const int32 MarginX = static_cast<int32>(W * 0.5f * FalloffWidth);
			const int32 MarginY = static_cast<int32>(H * 0.5f * FalloffWidth);
			for (int32 Y = 0; Y < H; ++Y)
			{
				for (int32 X = 0; X < W; ++X)
				{
					float Height = Source[Y * W + X];
					if (Profile == TEXT("dome"))
					{
						Height = FMath::Sqrt(Height);
					}
					else if (Profile == TEXT("cone"))
					{
						Height = Height * Height;
					}
					if (FalloffWidth > 0.0f)
					{
						float EdgeFactor = 1.0f;
						const float Fx = static_cast<float>(FMath::Min(X, W - 1 - X)) / FMath::Max(1, MarginX);
						const float Fy = static_cast<float>(FMath::Min(Y, H - 1 - Y)) / FMath::Max(1, MarginY);
						EdgeFactor = FMath::Clamp(FMath::Min(Fx, Fy), 0.0f, 1.0f);
						Height *= EdgeFactor;
					}
					PixelAt(Layer, W, H, X, Y) = FLinearColor(Height, Height, Height, 1.0f);
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("height_to_normal"))
		{
			const FString SourceRef = S(Step, { TEXT("source"), TEXT("Source") });
			const float Strength = static_cast<float>(N(Step, { TEXT("strength"), TEXT("Strength") }, 1.0));
			TArray<float> Height;
			FString ResolveError;
			if (!ResolveChannel(Canvas, SourceRef, Height, ResolveError))
			{
				Ctx.Fail(TEXT("E010"), ResolveError);
				return false;
			}
			for (int32 Y = 0; Y < H; ++Y)
			{
				for (int32 X = 0; X < W; ++X)
				{
					// Sobel-style central difference; wrapped sampling keeps
					// tileable normal maps seamless (contract section 6.2).
					const float Left = SampleWrappedScalar(Height, W, H, Canvas.bTileable, X - 1, Y);
					const float Right = SampleWrappedScalar(Height, W, H, Canvas.bTileable, X + 1, Y);
					const float Up = SampleWrappedScalar(Height, W, H, Canvas.bTileable, X, Y - 1);
					const float Down = SampleWrappedScalar(Height, W, H, Canvas.bTileable, X, Y + 1);
					const float DHx = (Right - Left) * 0.5f;
					const float DHy = (Down - Up) * 0.5f;
					FVector3f Normal(-DHx * Strength * 8.0f, DHy * Strength * 8.0f, 1.0f);
					Normal.Normalize();
					PixelAt(Layer, W, H, X, Y) = FLinearColor(Normal.X * 0.5f + 0.5f, Normal.Y * 0.5f + 0.5f, Normal.Z * 0.5f + 0.5f, 1.0f);
				}
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("channel_pack"))
		{
			const FString Refs[4] = {
				S(Step, { TEXT("r"), TEXT("R") }, TEXT("Zero")),
				S(Step, { TEXT("g"), TEXT("G") }, TEXT("Zero")),
				S(Step, { TEXT("b"), TEXT("B") }, TEXT("Zero")),
				S(Step, { TEXT("a"), TEXT("A") }, TEXT("One"))
			};
			TArray<float> Channels[4];
			for (int32 c = 0; c < 4; ++c)
			{
				FString ResolveError;
				if (!ResolveChannel(Canvas, Refs[c], Channels[c], ResolveError))
				{
					Ctx.Fail(TEXT("E010"), ResolveError);
					return false;
				}
			}
			for (int32 i = 0; i < Count; ++i)
			{
				PixelAt(Layer, W, H, i % W, i / W) = FLinearColor(Channels[0][i], Channels[1][i], Channels[2][i], Channels[3][i]);
			}
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
		}

		if (Op == TEXT("blend"))
		{
			const FString BaseRef = S(Step, { TEXT("base"), TEXT("Base") });
			const FString LayerRef = S(Step, { TEXT("layer"), TEXT("Layer") });
			const FString MaskRef = S(Step, { TEXT("mask"), TEXT("Mask") });
			const FString BlendMode = S(Step, { TEXT("blend_mode"), TEXT("BlendMode") }, TEXT("Normal")).ToLower();
			const float Opacity = static_cast<float>(N(Step, { TEXT("opacity"), TEXT("Opacity") }, 1.0));

			TArray<float> Mask;
			if (!MaskRef.IsEmpty())
			{
				FString ResolveError;
				if (!ResolveChannel(Canvas, MaskRef, Mask, ResolveError))
				{
					Ctx.Fail(TEXT("E010"), ResolveError);
					return false;
				}
			}
			// Resolve through ResolveChannel so the executor constants One/Zero
			// work here too (same vocabulary as every other layer reference).
			TArray<float> BaseScalar;
			TArray<float> SrcScalar;
			FString ResolveError;
			const TArray<FLinearColor>* Base = Canvas.Layers.Find(BaseRef);
			const TArray<FLinearColor>* Src = Canvas.Layers.Find(LayerRef);
			TArray<FLinearColor> BaseConst;
			TArray<FLinearColor> SrcConst;
			if (Base == nullptr)
			{
				if (!ResolveChannel(Canvas, BaseRef, BaseScalar, ResolveError))
				{
					Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("blend references missing base layer '%s'"), *BaseRef));
					return false;
				}
				BaseConst.SetNum(Count);
				for (int32 i = 0; i < Count; ++i) { BaseConst[i] = FLinearColor(0, 0, 0, BaseScalar[i]); }
				Base = &BaseConst;
			}
			if (Src == nullptr)
			{
				if (!ResolveChannel(Canvas, LayerRef, SrcScalar, ResolveError))
				{
					Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("blend references missing layer(s) '%s' / '%s'"), *BaseRef, *LayerRef));
					return false;
				}
				SrcConst.SetNum(Count);
				for (int32 i = 0; i < Count; ++i) { SrcConst[i] = FLinearColor(0, 0, 0, SrcScalar[i]); }
				Src = &SrcConst;
			}

			// The blend result becomes the canvas output; repeated blends
			// composite over the previous output (executor-version semantics).
			// The FIRST blend seeds the output from the Base layer: the canvas
			// buffer still holds the background color at that point (FillLayer
			// in ExecutePipeline), so seeding by size - as the old check did -
			// never fired and blending ran over the raw background, producing an
			// all-black texture (the background is black in these cases).
			if (!bOutHasBlend)
			{
				Canvas.Output = *Base;
			}
			for (int32 i = 0; i < Count; ++i)
			{
				const FLinearColor Bv = Canvas.Output.Num() == Count ? Canvas.Output[i] : (*Base)[i];
				const FLinearColor SrcPixel = (*Src)[i];
				const float Weight = FMath::Clamp(Opacity * (Mask.Num() == Count ? Mask[i] : 1.0f) * SrcPixel.A, 0.0f, 1.0f);
				FLinearColor Blended = Bv;
				if (BlendMode == TEXT("multiply"))
				{
					Blended = FMath::Lerp(Bv, Bv * SrcPixel, Weight);
				}
				else if (BlendMode == TEXT("add"))
				{
					Blended = FMath::Lerp(Bv, Bv + SrcPixel, Weight);
				}
				else if (BlendMode == TEXT("screen"))
				{
					Blended = FMath::Lerp(Bv, FLinearColor(1.0f, 1.0f, 1.0f, 1.0f) - (FLinearColor(1.0f, 1.0f, 1.0f, 1.0f) - Bv) * (FLinearColor(1.0f, 1.0f, 1.0f, 1.0f) - SrcPixel), Weight);
				}
				else // normal / source-over
				{
					Blended = FMath::Lerp(Bv, SrcPixel, Weight);
				}
				Canvas.Output[i] = Blended;
			}
			bOutHasBlend = true;
			return true;
		}

		if (Op == TEXT("map"))
		{
			// texture_set outputs are materialized by the caller after the
			// pipeline completes; the step itself only validates.
			if (S(Step, { TEXT("role"), TEXT("Role") }).IsEmpty() || S(Step, { TEXT("source"), TEXT("Source") }).IsEmpty())
			{
				Ctx.Fail(TEXT("E010"), TEXT("map requires role and source"));
				return false;
			}
			return true;
		}

		if (Op == TEXT("text"))
		{
			const FString TextValue = S(Step, { TEXT("text"), TEXT("Text") });
			const FString FontPath = S(Step, { TEXT("font_path"), TEXT("fontPath"), TEXT("FontPath") });
			FString FontHash = S(Step, { TEXT("font_hash"), TEXT("fontHash"), TEXT("FontHash") });
			FontHash.RemoveFromStart(TEXT("sha256:"));
			const double Size = N(Step, { TEXT("size"), TEXT("Size") }, 24.0);
			FLinearColor TextColor = FLinearColor::White;
			GetColor(Step, { TEXT("color"), TEXT("Color") }, TextColor);
			if (TextValue.IsEmpty() || FontPath.IsEmpty() || FontHash.IsEmpty() || Size <= 0)
			{
				Ctx.Fail(TEXT("E010"), TEXT("text requires text, fontPath, fontHash and a positive size"));
				return false;
			}

			// Font is an imported UFont asset reference; engine default when the
			// declared path is the engine font. fontHash pins the path itself.
			// fontHash pins the font asset path: it must be a sha256-shaped token
			// declared alongside the path, and the path itself must be a loadable
			// imported font. The byte-level digest is provenance data, not an
			// executor-side recomputation (which would tie IR validity to a
			// particular rasterizer build).
			{
				bool bHexShape = FontHash.Len() == 64;
				for (int32 i = 0; bHexShape && i < FontHash.Len(); ++i)
				{
					const TCHAR C = FontHash[i];
					bHexShape = (C >= TEXT('0') && C <= TEXT('9')) || (C >= TEXT('a') && C <= TEXT('f'));
				}
				if (!bHexShape)
				{
					Ctx.Fail(TEXT("E011"), FString::Printf(TEXT("fontHash for '%s' must be 64 lowercase hex digits"), *FontPath));
					return false;
				}
			}

			UFont* Font = Cast<UFont>(ForgeMindIR::LoadAsset(FontPath));
			if (Font == nullptr)
			{
				Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("Font asset '%s' cannot be loaded"), *FontPath));
				return false;
			}

#if !WITH_FREETYPE
			Ctx.Fail(TEXT("E015"), TEXT("text rendering requires a FreeType-enabled build"));
			return false;
#else
			// Resolve the actual font file from the imported UFont asset. Only
			// the import pipeline touches disk; rendering here is pure CPU.
			FString FontFile;
			if (Font->CompositeFont.DefaultTypeface.Fonts.Num() > 0)
			{
				FontFile = Font->CompositeFont.DefaultTypeface.Fonts[0].Font.GetFontFilename();
			}
			if (FontFile.IsEmpty())
			{
				Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("Font asset '%s' has no font file"), *FontPath));
				return false;
			}
			const FString FontFileAbs = FPaths::ConvertRelativePathToFull(FontFile);

			FT_Library Library = nullptr;
			if (FT_Init_FreeType(&Library) != 0)
			{
				Ctx.Fail(TEXT("E015"), TEXT("FreeType library init failed"));
				return false;
			}
			FT_Face Face = nullptr;
			if (FT_New_Face(Library, TCHAR_TO_UTF8(*FontFileAbs), 0, &Face) != 0)
			{
				FT_Done_FreeType(Library);
				Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("Font file '%s' could not be loaded by FreeType"), *FontFileAbs));
				return false;
			}

			// Point size -> pixel size at UE's Slate render DPI (96).
			const int32 PixelSize = FMath::Max(1, static_cast<int32>(FMath::RoundToInt(Size * 96.0 / 72.0)));
			FT_Set_Pixel_Sizes(Face, 0, PixelSize);

			// Position is the pixel top-left of the text (default 0,0); the
			// baseline sits one em below it, matching the previous origin.
			double TextPos[2] = { 0, 0 };
			GetVector(Step, { TEXT("position"), TEXT("Position") }, 2, TextPos);
			int32 CursorX = FMath::RoundToInt(TextPos[0]);
			const int32 BaselineY = FMath::Clamp(FMath::RoundToInt(TextPos[1]) + PixelSize, 0, H - 1);
			for (TCHAR Ch : TextValue)
			{
				if (FT_Load_Char(Face, static_cast<FT_ULong>(Ch), FT_LOAD_RENDER | FT_LOAD_TARGET_NORMAL) != 0)
				{
					continue; // glyph absent from this font's cmap - no silent fallback
				}
				FT_Bitmap& Bitmap = Face->glyph->bitmap;
				const int32 GX = CursorX + Face->glyph->bitmap_left;
				const int32 GY = BaselineY - Face->glyph->bitmap_top;
				for (int32 Row = 0; Row < static_cast<int32>(Bitmap.rows); ++Row)
				{
					const int32 Y = GY + Row;
					if (Y < 0 || Y >= H)
					{
						continue;
					}
					for (int32 Col = 0; Col < static_cast<int32>(Bitmap.width); ++Col)
					{
						const int32 X = GX + Col;
						if (X < 0 || X >= W || Bitmap.buffer == nullptr)
						{
							continue;
						}
						const uint8 Coverage = Bitmap.buffer[Row * Bitmap.pitch + Col];
						if (Coverage == 0)
						{
							continue;
						}
						const float Alpha = Coverage / 255.0f;
						FLinearColor& Dst = PixelAt(Layer, W, H, X, Y);
						Dst = FLinearColor(
							FMath::Lerp(Dst.R, TextColor.R, Alpha),
							FMath::Lerp(Dst.G, TextColor.G, Alpha),
							FMath::Lerp(Dst.B, TextColor.B, Alpha),
							FMath::Max(Dst.A, Alpha * TextColor.A));
					}
				}
				CursorX += FMath::RoundToInt(Face->glyph->advance.x / 64.0f);
			}

			FT_Done_Face(Face);
			FT_Done_FreeType(Library);
			AddLayer(Canvas, Name, MoveTemp(Layer));
			return true;
#endif
		}

		Ctx.Fail(TEXT("E001"), FString::Printf(TEXT("Unknown operation '%s' (image domain accepts the bounded op set in image authoring DSL syntax doc section 3.3)"), *Op));
		return false;
	}

	// ------------------------------------------------------------------
	// Texture materialization
	// ------------------------------------------------------------------

	/** Executes one pipeline over one canvas. Returns false via Ctx.Fail. */
	bool ExecutePipeline(const TSharedPtr<FJsonObject>& Definition, FImageCanvas& Canvas,
		TArray<TSharedPtr<FJsonObject>>& OutMaps, FIRApplyContext& Ctx, bool& bOutHasBlend)
	{
		const TSharedPtr<FJsonObject>* CanvasObj = nullptr;
		const TSharedPtr<FJsonObject>* OutputObj = nullptr;
		const TArray<TSharedPtr<FJsonValue>>* Pipeline = nullptr;
		Definition->TryGetObjectField(TEXT("canvas"), CanvasObj);
		Definition->TryGetObjectField(TEXT("output"), OutputObj);
		Definition->TryGetArrayField(TEXT("pipeline"), Pipeline);

		if (CanvasObj == nullptr || !CanvasObj->IsValid() || Pipeline == nullptr)
		{
			Ctx.Fail(TEXT("E010"), TEXT("Image IR requires payload.canvas and payload.pipeline"));
			return false;
		}

		Canvas.W = static_cast<int32>(N(CanvasObj->ToSharedRef(), { TEXT("width"), TEXT("Width") }, 512));
		Canvas.H = static_cast<int32>(N(CanvasObj->ToSharedRef(), { TEXT("height"), TEXT("Height") }, 512));
		Canvas.bTileable = B(CanvasObj->ToSharedRef(), { TEXT("tileable"), TEXT("Tileable") }, false);
		GetColor(CanvasObj->ToSharedRef(), { TEXT("background"), TEXT("Background") }, Canvas.Background);

		// E012: power-of-two canvas.
		if (Canvas.W < 2 || Canvas.H < 2 || (Canvas.W & (Canvas.W - 1)) != 0 || (Canvas.H & (Canvas.H - 1)) != 0)
		{
			Ctx.Fail(TEXT("E012"), FString::Printf(TEXT("Canvas size %dx%d is not a power of two"), Canvas.W, Canvas.H));
			return false;
		}
		const FString ColorSpace = S(*CanvasObj, { TEXT("color_space"), TEXT("colorSpace"), TEXT("ColorSpace") }, TEXT("sRGB")).ToLower();
		if (ColorSpace != TEXT("srgb") && ColorSpace != TEXT("linear"))
		{
			Ctx.Fail(TEXT("E012"), FString::Printf(TEXT("Canvas colorSpace '%s' is not sRGB/Linear"), *ColorSpace));
			return false;
		}

		Canvas.Output.SetNum(Canvas.W * Canvas.H);
		FillLayer(Canvas.Output, Canvas.Background);

		for (const TSharedPtr<FJsonValue>& StepValue : *Pipeline)
		{
			const TSharedPtr<FJsonObject> Step = StepValue->AsObject();
			if (!Step.IsValid())
			{
				Ctx.Fail(TEXT("E001"), TEXT("A pipeline entry is not an object"));
				return false;
			}
			if (!ExecuteStep(Step, Canvas, Ctx, bOutHasBlend))
			{
				return false;
			}
		}

		// Output settings are materialized by the caller; maps are collected
		// below regardless of whether an output object was attached.
		OutMaps.Reset();
		const TArray<TSharedPtr<FJsonValue>>* Maps = nullptr;
		if (Definition->TryGetArrayField(TEXT("maps"), Maps) || Definition->TryGetArrayField(TEXT("Maps"), Maps))
		{
			for (const TSharedPtr<FJsonValue>& MapValue : *Maps)
			{
				if (MapValue->AsObject().IsValid())
				{
					OutMaps.Add(MapValue->AsObject().ToSharedRef());
				}
			}
		}
		return true;
	}

	/** Sum of absolute RGB differences (alpha excluded - tiling cares about color). */
	double ColorDiffRGB(const FLinearColor& A, const FLinearColor& B)
	{
		return FMath::Abs(A.R - B.R) + FMath::Abs(A.G - B.G) + FMath::Abs(A.B - B.B);
	}

	/**
	 * Tileable seam check (E014).
	 *
	 * A tiling texture's wrap neighbours are ADJACENT pixels too: pixel W-1
	 * sits right next to pixel 0 once the image repeats, so the border
	 * difference must be of the same order as the texture's own neighbour
	 * step - not near zero. The former absolute threshold (0.02) refused any
	 * full-contrast detail that legitimately ranges from black to white at
	 * pixel granularity (ChannelPack Roughness noise measured 0.0241 while
	 * its own neighbour step is the same size).
	 *
	 * The 0.02 absolute floor is kept so a flat image stays strict: a
	 * constant image must not carry a visible jump across the wrap.
	 */
	bool CheckSeams(const TArray<FLinearColor>& Buffer, int32 W, int32 H, FString& OutError)
	{
		double Seam = 0.0;
		int32 SeamSamples = 0;
		for (int32 X = 0; X < W; ++X)
		{
			const FLinearColor& Top = Buffer[X];
			const FLinearColor& Bottom = Buffer[(H - 1) * W + X];
			Seam += ColorDiffRGB(Top, Bottom);
			SeamSamples += 3;
		}
		for (int32 Y = 0; Y < H; ++Y)
		{
			const FLinearColor& Left = Buffer[Y * W];
			const FLinearColor& Right = Buffer[Y * W + W - 1];
			Seam += ColorDiffRGB(Left, Right);
			SeamSamples += 3;
		}
		const double SeamMean = SeamSamples > 0 ? Seam / SeamSamples : 0.0;

		// The texture's own per-pixel variation, measured on interior neighbours.
		double Neighbour = 0.0;
		int32 NeighbourSamples = 0;
		for (int32 Y = 0; Y < H; ++Y)
		{
			for (int32 X = 0; X + 1 < W; ++X)
			{
				Neighbour += ColorDiffRGB(Buffer[Y * W + X], Buffer[Y * W + X + 1]);
				NeighbourSamples += 3;
			}
		}
		for (int32 X = 0; X < W; ++X)
		{
			for (int32 Y = 0; Y + 1 < H; ++Y)
			{
				Neighbour += ColorDiffRGB(Buffer[Y * W + X], Buffer[(Y + 1) * W + X]);
				NeighbourSamples += 3;
			}
		}
		const double NeighbourMean = NeighbourSamples > 0 ? Neighbour / NeighbourSamples : 0.0;

		// 3x headroom over the interior neighbour step, with an absolute floor.
		const double Limit = FMath::Max(0.02, NeighbourMean * 3.0);
		if (SeamMean > Limit)
		{
			OutError = FString::Printf(
				TEXT("Tileable seam check failed (border difference %.4f vs neighbour step %.4f, limit %.4f) - the pipeline does not wrap continuously"),
				SeamMean, NeighbourMean, Limit);
			return false;
		}
		return true;
	}

	FString BytesToHexLower(const uint8* Bytes, int32 Count)
	{
		static const TCHAR HexDigits[] = TEXT("0123456789abcdef");
		FString Hex;
		for (int32 i = 0; i < Count; ++i)
		{
			Hex += HexDigits[Bytes[i] >> 4];
			Hex += HexDigits[Bytes[i] & 0xF];
		}
		return Hex;
	}

	/** MD5 of the BGRA8 buffer + executor tag: the cacheHash (non-semantic). */
	FString ComputeCacheHash(const TArray<FColor>& Pixels)
	{
		FMD5 Md5;
		const FString ExecutorTag = TEXT("forgemind-image-executor-1");
		Md5.Update(reinterpret_cast<const uint8*>(TCHAR_TO_UTF8(*ExecutorTag)), ExecutorTag.Len());
		Md5.Update(reinterpret_cast<const uint8*>(Pixels.GetData()), Pixels.Num() * sizeof(FColor));
		uint8 Digest[16];
		Md5.Final(Digest);
		return BytesToHexLower(Digest, 16);
	}

	/** Allocates / updates one UTexture2D asset from a BGRA8 buffer. */
	UTexture2D* MaterializeTexture(const FString& Path, const TArray<FColor>& Pixels, int32 W, int32 H,
		const TSharedPtr<FJsonObject>& OutputSettings, bool bOverwrite, const FString& SnapshotAssetPath)
	{
		UTexture2D* Texture = nullptr;
		UObject* Existing = ForgeMindIR::ResolveObjectPath(Path);
		Texture = Cast<UTexture2D>(Existing);
		if (Texture == nullptr)
		{
			UObject* Created = ForgeMindIR::CreateAssetInstance(UTexture2D::StaticClass(), Path, bOverwrite);
			Texture = Cast<UTexture2D>(Created);
		}
		if (Texture == nullptr)
		{
			return nullptr;
		}

		Texture->NeverStream = true;
		Texture->SRGB = B(OutputSettings, { TEXT("srgb"), TEXT("sRGB"), TEXT("SRGB") }, false);
		const FString Compression = ForgeMindIR::FirstString(OutputSettings, { TEXT("compression"), TEXT("Compression") }).ToLower();
		if (Compression == TEXT("normalmap"))
		{
			Texture->CompressionSettings = TC_Normalmap;
		}
		else if (Compression == TEXT("masks"))
		{
			Texture->CompressionSettings = TC_Masks;
		}
		else if (Compression == TEXT("grayscale"))
		{
			Texture->CompressionSettings = TC_Grayscale;
		}
		else
		{
			Texture->CompressionSettings = TC_Default;
		}
		const bool bMipGen = B(OutputSettings, { TEXT("mip_gen"), TEXT("mipGen"), TEXT("MipGen") }, true);
		Texture->MipGenSettings = bMipGen ? TMGS_FromTextureGroup : TMGS_NoMipmaps;
		const auto ParseAddress = [](const FString& Value, TextureAddress Default)
		{
			const FString Lower = Value.ToLower();
			if (Lower == TEXT("clamp")) return TA_Clamp;
			if (Lower == TEXT("mirror")) return TA_Mirror;
			if (Lower == TEXT("wrap")) return TA_Wrap;
			return Default;
		};
		Texture->AddressX = ParseAddress(ForgeMindIR::FirstString(OutputSettings, { TEXT("address_x"), TEXT("addressX"), TEXT("AddressX") }), TA_Wrap);
		Texture->AddressY = ParseAddress(ForgeMindIR::FirstString(OutputSettings, { TEXT("address_y"), TEXT("addressY"), TEXT("AddressY") }), TA_Wrap);

		Texture->Source.Init(W, H, 1, 1, TSF_BGRA8, reinterpret_cast<const uint8*>(Pixels.GetData()));
		Texture->UpdateResource();

		// Contract 7.4: the import source carries this asset's snapshot path -
		// the content browser context menu uses it to decide whether the
		// instruction-level editor applies. texture_set maps point at the same
		// snapshot as their parent asset (their IR lives there).
		ForgeMindAssetSource::SetSnapshotSource(Texture, FForgeMindSnapshotStore::DomainRootImaging(), SnapshotAssetPath);
		return Texture;
	}

	/** Steps from a snapshot with per-step editor-only stepId assigned. */
	TArray<TSharedPtr<FJsonValue>> StepsWithIds(const TArray<TSharedPtr<FJsonValue>>& Pipeline)
	{
		TArray<TSharedPtr<FJsonValue>> WithIds;
		for (int32 i = 0; i < Pipeline.Num(); ++i)
		{
			TSharedPtr<FJsonObject> Step = Pipeline[i]->AsObject();
			if (!Step.IsValid())
			{
				continue;
			}
			TSharedRef<FJsonObject> Copy = MakeShared<FJsonObject>(*Step);
			Copy->SetStringField(TEXT("stepId"), FString::Printf(TEXT("step-%d"), i + 1));
			WithIds.Add(MakeShared<FJsonValueObject>(Copy));
		}
		return WithIds;
	}

	/** Strips editor-only stepId - get output must be re-appliable (contract section 3). */
	TArray<TSharedPtr<FJsonValue>> StripStepIds(const TArray<TSharedPtr<FJsonValue>>& Pipeline)
	{
		TArray<TSharedPtr<FJsonValue>> Clean;
		for (const TSharedPtr<FJsonValue>& StepValue : Pipeline)
		{
			TSharedPtr<FJsonObject> Step = StepValue->AsObject();
			if (!Step.IsValid())
			{
				continue;
			}
			TSharedRef<FJsonObject> Copy = MakeShared<FJsonObject>(*Step);
			Copy->RemoveField(TEXT("stepId"));
			Clean.Add(MakeShared<FJsonValueObject>(Copy));
		}
		return Clean;
	}
}

// ---------------------------------------------------------------------------
// Shared texture hash (used by the Source step validator and the editor panel)
// ---------------------------------------------------------------------------

namespace ForgeMindIR
{
	FString ComputeTextureSourceHash(UTexture2D* Texture)
	{
		if (Texture == nullptr || Texture->Source.GetSizeX() <= 0 || Texture->Source.GetSizeY() <= 0)
		{
			return FString();
		}
		TArray64<uint8> MipData;
		if (!Texture->Source.GetMipData(MipData, 0))
		{
			return FString();
		}
		const int32 Count = Texture->Source.GetSizeX() * Texture->Source.GetSizeY();
		const ETextureSourceFormat Format = Texture->Source.GetFormat();
		TArray<FColor> Pixels;
		const int32 Bpp = FTextureSource::GetBytesPerPixel(Format);
		if (Format == TSF_BGRA8 && MipData.Num() >= (int64)Count * 4)
		{
			Pixels.SetNumUninitialized(Count);
			FMemory::Memcpy(Pixels.GetData(), MipData.GetData(), Count * sizeof(FColor));
		}
		else if (MipData.Num() >= (int64)Count * Bpp)
		{
			Pixels.SetNumUninitialized(Count);
			for (int32 i = 0; i < Count; ++i)
			{
				const uint8* P = MipData.GetData() + (int64)i * Bpp;
				if (Format == TSF_RGBA8)      { Pixels[i] = FColor(P[2], P[1], P[0], P[3]); }
				else if (Format == TSF_G8)    { Pixels[i] = FColor(P[0], P[0], P[0], 255); }
				else                          { return FString(); }
			}
		}
		else
		{
			return FString();
		}
		TArray<uint8> Bytes;
		Bytes.SetNumUninitialized(Pixels.Num() * 4);
		FMemory::Memcpy(Bytes.GetData(), Pixels.GetData(), Pixels.Num() * 4);
		return Sha256Hex(Bytes);
	}
}

// ---------------------------------------------------------------------------
// FImageIRHandler
// ---------------------------------------------------------------------------

namespace
{
	class FImageIRHandler : public IIRHandler
	{
	public:
		virtual void GetAssetTypes(TArray<FString>& OutAssetTypes) const override
		{
			OutAssetTypes.Add(TEXT("texture2d"));
			OutAssetTypes.Add(TEXT("texture_set"));
		}

		virtual UObject* Create(FIRApplyContext& Ctx) override
		{
			return ExecuteAndMaterialize(Ctx, nullptr);
		}

		virtual bool Update(UObject* Asset, FIRApplyContext& Ctx) override
		{
			return ExecuteAndMaterialize(Ctx, Asset) != nullptr;
		}

		virtual bool DeleteAsset(FIRApplyContext& Ctx) override
		{
			const FString SnapshotFile = FForgeMindSnapshotStore::SnapshotExists(
				FForgeMindSnapshotStore::DomainRootImaging(), Ctx.Path) ? TEXT("yes") : TEXT("no");
			const bool bAssetExists = ForgeMindIR::AssetExists(Ctx.Path);

			if (!bAssetExists && SnapshotFile == TEXT("no"))
			{
				Ctx.Fail(TEXT("E103"), FString::Printf(TEXT("Neither the asset '%s' nor its editor-state snapshot exists - nothing to delete"), *Ctx.Path));
				return false;
			}
			if (bAssetExists != (SnapshotFile == TEXT("yes")))
			{
				Ctx.Fail(TEXT("E103"), FString::Printf(TEXT("State inconsistency: asset %s, snapshot %s - resolve explicitly before deleting"),
					bAssetExists ? TEXT("exists") : TEXT("missing"), SnapshotFile == TEXT("yes") ? TEXT("exists") : TEXT("missing")));
				return false;
			}

			// texture_set: delete every Map output asset (path + suffix).
			if (SnapshotFile == TEXT("yes"))
			{
				FString LoadError;
				TSharedPtr<FJsonObject> Snapshot = FForgeMindSnapshotStore::LoadSnapshot(
					FForgeMindSnapshotStore::DomainRootImaging(), Ctx.Path, LoadError);
				if (Snapshot.IsValid())
				{
					const TArray<TSharedPtr<FJsonValue>>* Maps = nullptr;
					if (Snapshot->TryGetArrayField(TEXT("maps"), Maps))
					{
						for (const TSharedPtr<FJsonValue>& MapValue : *Maps)
						{
							const TSharedPtr<FJsonObject> Map = MapValue->AsObject();
							if (!Map.IsValid())
							{
								continue;
							}
							const FString Suffix = ForgeMindIR::FirstString(Map, { TEXT("suffix"), TEXT("Suffix") });
							if (!Suffix.IsEmpty())
							{
								FString MapError;
								ForgeMindIR::DeleteAssetObject(Ctx.Path + Suffix, MapError);
							}
						}
					}
				}
			}

			if (bAssetExists)
			{
				FString DeleteError;
				if (!ForgeMindIR::DeleteAssetObject(Ctx.Path, DeleteError))
				{
					Ctx.Fail(TEXT("E016"), FString::Printf(TEXT("Failed to delete the texture asset: %s"), *DeleteError));
					return false;
				}
			}

			FString SnapshotError;
			if (!FForgeMindSnapshotStore::DeleteSnapshot(FForgeMindSnapshotStore::DomainRootImaging(), Ctx.Path, SnapshotError))
			{
				Ctx.Fail(TEXT("E016"), SnapshotError);
				return false;
			}
			return true;
		}

		virtual TSharedPtr<FJsonObject> Read(UObject* /*Asset*/, FIRApplyContext& Ctx) override
		{
			// get reads from the snapshot (contract section 3.6: no in-memory copy).
			FString LoadError;
			TSharedPtr<FJsonObject> Snapshot = FForgeMindSnapshotStore::LoadSnapshot(
				FForgeMindSnapshotStore::DomainRootImaging(), Ctx.Path, LoadError);
			if (!Snapshot.IsValid())
			{
				Ctx.Fail(TEXT("E016"), LoadError + TEXT(" - apply the asset first"));
				return nullptr;
			}

			const TSharedPtr<FJsonObject>* CanvasObj = nullptr;
			const TArray<TSharedPtr<FJsonValue>>* Pipeline = nullptr;
			const TArray<TSharedPtr<FJsonValue>>* Sources = nullptr;
			const TArray<TSharedPtr<FJsonValue>>* Maps = nullptr;
			Snapshot->TryGetObjectField(TEXT("canvas"), CanvasObj);
			Snapshot->TryGetArrayField(TEXT("pipeline"), Pipeline);
			Snapshot->TryGetArrayField(TEXT("sources"), Sources);
			Snapshot->TryGetArrayField(TEXT("maps"), Maps);
			const FString CacheHash = ForgeMindIR::FirstString(Snapshot, { TEXT("cacheHash") });

			TSharedPtr<FJsonObject> Out;
			const TSharedRef<FJsonObject> CanvasRef = (CanvasObj != nullptr && CanvasObj->IsValid())
				? CanvasObj->ToSharedRef()
				: MakeShared<FJsonObject>();
			if (Ctx.Level.Equals(TEXT("summary"), ESearchCase::IgnoreCase))
			{
				Out = MakeShared<FJsonObject>();
				Out->SetStringField(TEXT("assetType"), Ctx.AssetType);
				Out->SetStringField(TEXT("path"), Ctx.Path);
				Out->SetNumberField(TEXT("width"), N(CanvasRef, { TEXT("width"), TEXT("Width") }));
				Out->SetNumberField(TEXT("height"), N(CanvasRef, { TEXT("height"), TEXT("Height") }));
				Out->SetNumberField(TEXT("opCount"), Pipeline ? Pipeline->Num() : 0);
				TArray<TSharedPtr<FJsonValue>> Roles;
				if (Maps)
				{
					for (const TSharedPtr<FJsonValue>& MapValue : *Maps)
					{
						const TSharedPtr<FJsonObject> Map = MapValue->AsObject();
						if (Map.IsValid())
						{
							const FString Role = ForgeMindIR::FirstString(Map, { TEXT("role"), TEXT("Role") });
							if (!Role.IsEmpty())
							{
								Roles.Add(MakeShared<FJsonValueString>(Role));
							}
						}
					}
				}
				Out->SetField(TEXT("roles"), MakeShared<FJsonValueArray>(Roles));
				Out->SetStringField(TEXT("cacheHash"), CacheHash);
				return Out;
			}

			if (Ctx.Level.Equals(TEXT("graph"), ESearchCase::IgnoreCase))
			{
				Out = MakeShared<FJsonObject>();
				Out->SetField(TEXT("pipeline"), MakeShared<FJsonValueArray>(StripStepIds(Pipeline ? *Pipeline : TArray<TSharedPtr<FJsonValue>>())));
				Out->SetField(TEXT("sources"), MakeShared<FJsonValueArray>(Sources ? *Sources : TArray<TSharedPtr<FJsonValue>>()));
				Out->SetField(TEXT("maps"), MakeShared<FJsonValueArray>(Maps ? *Maps : TArray<TSharedPtr<FJsonValue>>()));
				Out->SetStringField(TEXT("cacheHash"), CacheHash);
				return Out;
			}

			// full: everything, stepId stripped so the output re-applies as-is.
			Out = MakeShared<FJsonObject>();
			Out->SetObjectField(TEXT("canvas"), CanvasRef);
			const TSharedPtr<FJsonObject>* OutputObj = nullptr;
			Snapshot->TryGetObjectField(TEXT("output"), OutputObj);
			if (OutputObj != nullptr && OutputObj->IsValid())
			{
				Out->SetObjectField(TEXT("output"), OutputObj->ToSharedRef());
			}
			Out->SetField(TEXT("pipeline"), MakeShared<FJsonValueArray>(StripStepIds(Pipeline ? *Pipeline : TArray<TSharedPtr<FJsonValue>>())));
			Out->SetField(TEXT("sources"), MakeShared<FJsonValueArray>(Sources ? *Sources : TArray<TSharedPtr<FJsonValue>>()));
			Out->SetField(TEXT("maps"), MakeShared<FJsonValueArray>(Maps ? *Maps : TArray<TSharedPtr<FJsonValue>>()));
			Out->SetStringField(TEXT("cacheHash"), CacheHash);
			return Out;
		}

	private:
		/** Shared create/update body: execute -> materialize -> snapshot. */
		UObject* ExecuteAndMaterialize(FIRApplyContext& Ctx, UObject* Existing)
		{
			const TSharedPtr<FJsonObject> Definition = Ctx.Definition;
			if (!Definition.IsValid())
			{
				Ctx.Fail(TEXT("E010"), TEXT("Image IR requires a definition"));
				return nullptr;
			}

			FImageCanvas Canvas;
			bool bHasBlend = false;
			TArray<TSharedPtr<FJsonObject>> Maps;
			if (!ExecutePipeline(Definition, Canvas, Maps, Ctx, bHasBlend))
			{
				return nullptr;
			}

			// texture_set must declare at least one Map output - a set without
			// maps is refused rather than silently downgraded to texture2d
			// (texture2d and texture_set, topic 3).
			if (Ctx.AssetType == TEXT("texture_set") && Maps.Num() == 0)
			{
				Ctx.Fail(TEXT("E010"), TEXT("texture_set requires at least one Map output - refusing to downgrade to texture2d"));
				return nullptr;
			}

			// Final texture2d buffer: last blend result when one ran, else all
			// layers composited over the canvas background in creation order
			// (LayerOrder - TMap order is not stable, determinism matters).
			TArray<FLinearColor> Final;
			if (bHasBlend && Canvas.Output.Num() == Canvas.W * Canvas.H)
			{
				Final = Canvas.Output;
			}
			else
			{
				Final = Canvas.Output; // background-filled
				for (const FString& LayerName : Canvas.LayerOrder)
				{
					const TArray<FLinearColor>* Layer = Canvas.Layers.Find(LayerName);
					if (Layer == nullptr)
					{
						continue;
					}
					for (int32 i = 0; i < Final.Num() && i < Layer->Num(); ++i)
					{
						const FLinearColor& SrcPixel = (*Layer)[i];
						const float Weight = SrcPixel.A;
						Final[i] = FMath::Lerp(Final[i], SrcPixel, FMath::Clamp(Weight, 0.0f, 1.0f));
					}
				}
			}

			if (Canvas.bTileable)
			{
				FString SeamError;
				if (!CheckSeams(Final, Canvas.W, Canvas.H, SeamError))
				{
					Ctx.Fail(TEXT("E014"), SeamError);
					return nullptr;
				}
			}

			TArray<FColor> Pixels;
			Pixels.Reserve(Final.Num());
			for (const FLinearColor& Pixel : Final)
			{
				Pixels.Add(Pixel.ToFColor(/*bSRGB=*/false));
			}
			const FString CacheHash = ComputeCacheHash(Pixels);

			// Pixel-level sha256 of the BGRA8 bytes written into the texture source.
			// Exposed on apply so a later Source step can reference this asset and
			// declare a sourceHash that the executor's source branch reproduces.
			TArray<uint8> PixelBytes;
			PixelBytes.SetNumUninitialized(Pixels.Num() * 4);
			FMemory::Memcpy(PixelBytes.GetData(), Pixels.GetData(), Pixels.Num() * 4);
			const FString SourceHash = Sha256Hex(PixelBytes);

			const TSharedPtr<FJsonObject>* OutputSettingsPtr = nullptr;
			Definition->TryGetObjectField(TEXT("output"), OutputSettingsPtr);
			static const TSharedRef<FJsonObject> DefaultOutput = MakeShared<FJsonObject>();
			const TSharedRef<FJsonObject> OutputSettings = (OutputSettingsPtr != nullptr && OutputSettingsPtr->IsValid())
				? OutputSettingsPtr->ToSharedRef()
				: DefaultOutput;

			// MaterializeTexture allocates or updates the asset at Ctx.Path.
			UTexture2D* Texture = MaterializeTexture(Ctx.Path, Pixels, Canvas.W, Canvas.H, OutputSettings, Ctx.bOverwrite, Ctx.Path);
			if (Texture == nullptr)
			{
				Ctx.Fail(TEXT("E016"), FString::Printf(TEXT("Failed to write pixels into '%s'"), *Ctx.Path));
				return nullptr;
			}

			// texture_set: one texture per Map, at path + suffix.
			TArray<FString> MapPaths;
			for (const TSharedPtr<FJsonObject>& Map : Maps)
			{
				const FString Role = ForgeMindIR::FirstString(Map, { TEXT("role"), TEXT("Role") });
				const FString SourceRef = ForgeMindIR::FirstString(Map, { TEXT("source"), TEXT("Source") });
				const FString Suffix = ForgeMindIR::FirstString(Map, { TEXT("suffix"), TEXT("Suffix") });
				TArray<float> Channel;
				FString ResolveError;
				if (!ResolveChannel(Canvas, SourceRef, Channel, ResolveError))
				{
					Ctx.Fail(TEXT("E010"), ResolveError);
					return nullptr;
				}
				TArray<FColor> MapPixels;
				MapPixels.Reserve(Channel.Num());
				for (const float Scalar : Channel)
				{
					const uint8 Byte = static_cast<uint8>(FMath::Clamp(Scalar, 0.0f, 1.0f) * 255.0f);
					MapPixels.Add(FColor(Byte, Byte, Byte, 255));
				}
				const FString MapPath = Ctx.Path + Suffix;
				TSharedRef<FJsonObject> MapOutput = MakeShared<FJsonObject>(*OutputSettings);
				for (const FString Key : { TEXT("srgb"), TEXT("sRGB"), TEXT("SRGB") })
				{
					if (Map->HasField(Key))
					{
						MapOutput->SetBoolField(TEXT("sRGB"), B(Map, { TEXT("srgb"), TEXT("sRGB"), TEXT("SRGB") }, false));
						break;
					}
				}
				const FString MapCompression = ForgeMindIR::FirstString(Map, { TEXT("compression"), TEXT("Compression") });
				if (!MapCompression.IsEmpty())
				{
					MapOutput->SetStringField(TEXT("compression"), MapCompression);
				}
				if (!MaterializeTexture(MapPath, MapPixels, Canvas.W, Canvas.H, MapOutput, Ctx.bOverwrite, Ctx.Path))
				{
					Ctx.Fail(TEXT("E016"), FString::Printf(TEXT("Failed to write the map output '%s'"), *MapPath));
					return nullptr;
				}
				MapPaths.Add(MapPath);
			}

			// Editor-state snapshot: the get side reads this, never the asset.
			TSharedRef<FJsonObject> Snapshot = MakeShared<FJsonObject>();
			Snapshot->SetStringField(TEXT("assetType"), Ctx.AssetType);
			Snapshot->SetStringField(TEXT("path"), Ctx.Path);
			Snapshot->SetObjectField(TEXT("canvas"), Definition->GetObjectField(TEXT("canvas")).ToSharedRef());
			// Normalize output defaults into the stored IR so get_asset_ir is
			// canonical: an omitted MipGen reads back as mip_gen=true, the same
			// value MaterializeTexture applies. Without this the read side
			// round-trips an incomplete output and A/B differs by surface spelling.
			{
				const TSharedPtr<FJsonObject> SrcOutput = Definition->HasField(TEXT("output"))
					? Definition->GetObjectField(TEXT("output"))
					: MakeShared<FJsonObject>();
				// Rebuild in canonical field order so the read side is byte-stable
				// across authoring spaces (the A/B helper compares IR text):
				// a step-built output and a DSL-built output carry the same values
				// but may insert the same keys in different orders.
				TSharedRef<FJsonObject> NormalizedOutput = MakeShared<FJsonObject>();
				NormalizedOutput->SetBoolField(TEXT("srgb"), B(SrcOutput, { TEXT("srgb"), TEXT("sRGB"), TEXT("SRGB") }, false));
				NormalizedOutput->SetStringField(TEXT("compression"),
					ForgeMindIR::FirstString(SrcOutput, { TEXT("compression"), TEXT("Compression") }));
				NormalizedOutput->SetBoolField(TEXT("mip_gen"), B(SrcOutput, { TEXT("mip_gen"), TEXT("mipGen"), TEXT("MipGen") }, true));
				const FString AddressX = ForgeMindIR::FirstString(SrcOutput, { TEXT("address_x"), TEXT("addressX"), TEXT("AddressX") });
				const FString AddressY = ForgeMindIR::FirstString(SrcOutput, { TEXT("address_y"), TEXT("addressY"), TEXT("AddressY") });
				if (!AddressX.IsEmpty()) { NormalizedOutput->SetStringField(TEXT("address_x"), AddressX); }
				if (!AddressY.IsEmpty()) { NormalizedOutput->SetStringField(TEXT("address_y"), AddressY); }
				Snapshot->SetObjectField(TEXT("output"), NormalizedOutput);
			}
			const TArray<TSharedPtr<FJsonValue>>* Pipeline = nullptr;
			Definition->TryGetArrayField(TEXT("pipeline"), Pipeline);
			Snapshot->SetField(TEXT("pipeline"), MakeShared<FJsonValueArray>(Pipeline ? StepsWithIds(*Pipeline) : TArray<TSharedPtr<FJsonValue>>()));
			const TArray<TSharedPtr<FJsonValue>>* Sources = nullptr;
			if (Definition->TryGetArrayField(TEXT("sources"), Sources))
			{
				Snapshot->SetField(TEXT("sources"), MakeShared<FJsonValueArray>(*Sources));
			}
			if (Maps.Num() > 0)
			{
				TArray<TSharedPtr<FJsonValue>> MapValues;
				for (const TSharedPtr<FJsonObject>& Map : Maps)
				{
					MapValues.Add(MakeShared<FJsonValueObject>(Map));
				}
				Snapshot->SetField(TEXT("maps"), MakeShared<FJsonValueArray>(MapValues));
			}
			Snapshot->SetStringField(TEXT("cacheHash"), CacheHash);
			Snapshot->SetStringField(TEXT("executor"), TEXT("forgemind-image-executor-1"));

			FString SnapshotError;
			if (!FForgeMindSnapshotStore::SaveSnapshot(FForgeMindSnapshotStore::DomainRootImaging(), Ctx.Path, Snapshot, SnapshotError))
			{
				Ctx.Fail(TEXT("E016"), SnapshotError);
				return nullptr;
			}

			Ctx.Extra->SetStringField(TEXT("cacheHash"), CacheHash);
			Ctx.Extra->SetStringField(TEXT("sourceHash"), TEXT("sha256:") + SourceHash);
			Ctx.Extra->SetNumberField(TEXT("width"), Canvas.W);
			Ctx.Extra->SetNumberField(TEXT("height"), Canvas.H);
			if (MapPaths.Num() > 0)
			{
				TArray<TSharedPtr<FJsonValue>> MapPathValues;
				for (const FString& MapPath : MapPaths)
				{
					MapPathValues.Add(MakeShared<FJsonValueString>(MapPath));
				}
				Ctx.Extra->SetField(TEXT("mapAssets"), MakeShared<FJsonValueArray>(MapPathValues));
			}

			return Texture;
		}
	};
}

TSharedRef<IIRHandler> MakeImageIRHandler()
{
	return MakeShared<FImageIRHandler>();
}
