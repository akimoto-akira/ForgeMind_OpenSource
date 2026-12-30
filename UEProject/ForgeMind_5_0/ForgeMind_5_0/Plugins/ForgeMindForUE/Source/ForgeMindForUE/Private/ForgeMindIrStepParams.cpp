// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// JSON <-> schema conversion for the instruction-level editor panel's
// details view (YDoc UE 5.0 common ground contract, section 7).
//
// The IR vocabulary is snake_case JSON with flat arrays for colours and
// points; the schema objects are UPROPERTY instances so the details view
// can edit them. This file is the only place that knows both shapes.

#include "ForgeMindIrStepParams.h"

#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"
#include "UObject/UnrealType.h"
#include "UObject/UObjectGlobals.h"

namespace
{
	/** FontPath -> font_path, the IR key spelling (image authoring DSL syntax doc section 3.3). */
	FString PascalToSnake(const FString& Name)
	{
		FString Out;
		for (int32 Index = 0; Index < Name.Len(); ++Index)
		{
			const TCHAR Char = Name[Index];
			if (FChar::IsUpper(Char))
			{
				if (Index > 0)
				{
					Out.AppendChar(TEXT('_'));
				}
				Out.AppendChar(FChar::ToLower(Char));
			}
			else
			{
				Out.AppendChar(Char);
			}
		}
		return Out;
	}

	bool JsonNumbers(const TSharedPtr<FJsonValue>& Value, TArray<double>& Out)
	{
		if (!Value.IsValid() || Value->Type != EJson::Array)
		{
			return false;
		}
		for (const TSharedPtr<FJsonValue>& Item : Value->AsArray())
		{
			if (!Item.IsValid() || Item->Type != EJson::Number)
			{
				return false;
			}
			Out.Add(Item->AsNumber());
		}
		return true;
	}

	TSharedPtr<FJsonValue> MakeNumbers(const TArray<double>& Numbers)
	{
		TArray<TSharedPtr<FJsonValue>> Values;
		for (const double Number : Numbers)
		{
			Values.Add(MakeShared<FJsonValueNumber>(Number));
		}
		return MakeShared<FJsonValueArray>(Values);
	}

	/** One JSON value into one UPROPERTY, honouring the IR's array shapes. */
	void FillProperty(FProperty* Property, void* Address, const TSharedPtr<FJsonValue>& Value)
	{
		if (!Value.IsValid())
		{
			return;
		}

		if (FStructProperty* StructProperty = CastField<FStructProperty>(Property))
		{
			TArray<double> Numbers;
			if (!JsonNumbers(Value, Numbers))
			{
				return;
			}
			if (StructProperty->Struct == TBaseStructure<FLinearColor>::Get() && Numbers.Num() == 4)
			{
				*static_cast<FLinearColor*>(Address) = FLinearColor(
					static_cast<float>(Numbers[0]), static_cast<float>(Numbers[1]),
					static_cast<float>(Numbers[2]), static_cast<float>(Numbers[3]));
			}
			else if (StructProperty->Struct == TBaseStructure<FVector2D>::Get() && Numbers.Num() == 2)
			{
				*static_cast<FVector2D*>(Address) = FVector2D(Numbers[0], Numbers[1]);
			}
			else if (StructProperty->Struct == TBaseStructure<FVector>::Get() && Numbers.Num() >= 3)
			{
				*static_cast<FVector*>(Address) = FVector(Numbers[0], Numbers[1], Numbers[2]);
			}
			else if (StructProperty->Struct == FForgeMindIrRect::StaticStruct() && Numbers.Num() == 4)
			{
				FForgeMindIrRect& Rect = *static_cast<FForgeMindIrRect*>(Address);
				Rect.X = static_cast<float>(Numbers[0]);
				Rect.Y = static_cast<float>(Numbers[1]);
				Rect.Width = static_cast<float>(Numbers[2]);
				Rect.Height = static_cast<float>(Numbers[3]);
			}
			return;
		}

		if (FArrayProperty* ArrayProperty = CastField<FArrayProperty>(Property))
		{
			if (Value->Type != EJson::Array)
			{
				return;
			}
			FStructProperty* InnerStruct = CastField<FStructProperty>(ArrayProperty->Inner);
			FScriptArrayHelper Helper(ArrayProperty, Address);
			if (InnerStruct != nullptr && InnerStruct->Struct == TBaseStructure<FVector2D>::Get())
			{
				Helper.EmptyValues();
				for (const TSharedPtr<FJsonValue>& Item : Value->AsArray())
				{
					TArray<double> Numbers;
					if (!JsonNumbers(Item, Numbers) || Numbers.Num() != 2)
					{
						continue;
					}
					const int32 Index = Helper.AddValue();
					*reinterpret_cast<FVector2D*>(Helper.GetRawPtr(Index)) = FVector2D(Numbers[0], Numbers[1]);
				}
			}
			else if (InnerStruct != nullptr && InnerStruct->Struct == FForgeMindIrGradientStop::StaticStruct())
			{
				Helper.EmptyValues();
				for (const TSharedPtr<FJsonValue>& Item : Value->AsArray())
				{
					if (!Item.IsValid() || Item->Type != EJson::Array)
					{
						continue;
					}
					const TArray<TSharedPtr<FJsonValue>>& Pair = Item->AsArray();
					if (Pair.Num() != 2 || !Pair[0].IsValid() || Pair[0]->Type != EJson::Number)
					{
						continue;
					}
					TArray<double> Rgba;
					if (!JsonNumbers(Pair[1], Rgba) || Rgba.Num() != 4)
					{
						continue;
					}
					FForgeMindIrGradientStop Stop;
					Stop.Position = static_cast<float>(Pair[0]->AsNumber());
					Stop.Color = FLinearColor(
						static_cast<float>(Rgba[0]), static_cast<float>(Rgba[1]),
						static_cast<float>(Rgba[2]), static_cast<float>(Rgba[3]));
					const int32 Index = Helper.AddValue();
					*reinterpret_cast<FForgeMindIrGradientStop*>(Helper.GetRawPtr(Index)) = Stop;
				}
			}
			else if (ArrayProperty->Inner->IsA<FDoubleProperty>())
			{
				TArray<double> Numbers;
				if (!JsonNumbers(Value, Numbers))
				{
					return;
				}
				Helper.EmptyValues();
				for (const double Number : Numbers)
				{
					const int32 Index = Helper.AddValue();
					*reinterpret_cast<double*>(Helper.GetRawPtr(Index)) = Number;
				}
			}
			return;
		}

		if (FBoolProperty* BoolProperty = CastField<FBoolProperty>(Property))
		{
			if (Value->Type == EJson::Boolean)
			{
				BoolProperty->SetPropertyValue(Address, Value->AsBool());
			}
			return;
		}
		if (FIntProperty* IntProperty = CastField<FIntProperty>(Property))
		{
			if (Value->Type == EJson::Number)
			{
				IntProperty->SetPropertyValue(Address, FMath::RoundToInt(Value->AsNumber()));
			}
			return;
		}
		if (FFloatProperty* FloatProperty = CastField<FFloatProperty>(Property))
		{
			if (Value->Type == EJson::Number)
			{
				FloatProperty->SetPropertyValue(Address, static_cast<float>(Value->AsNumber()));
			}
			return;
		}
		if (FDoubleProperty* DoubleProperty = CastField<FDoubleProperty>(Property))
		{
			if (Value->Type == EJson::Number)
			{
				DoubleProperty->SetPropertyValue(Address, Value->AsNumber());
			}
			return;
		}
		if (FStrProperty* StrProperty = CastField<FStrProperty>(Property))
		{
			if (Value->Type == EJson::String)
			{
				StrProperty->SetPropertyValue(Address, Value->AsString());
			}
			return;
		}
		if (FSoftObjectProperty* SoftProperty = CastField<FSoftObjectProperty>(Property))
		{
			if (Value->Type == EJson::String)
			{
				FSoftObjectPtr Ptr;
				Ptr = FSoftObjectPath(Value->AsString());
				SoftProperty->SetPropertyValue(Address, Ptr);
			}
			return;
		}
		if (FEnumProperty* EnumProperty = CastField<FEnumProperty>(Property))
		{
			if (Value->Type == EJson::String)
			{
				const FString Text = Value->AsString();
				UEnum* Enum = EnumProperty->GetEnum();
				for (int32 i = 0; i < Enum->NumEnums(); ++i)
				{
					FString Name = Enum->GetNameStringByIndex(i);
					const int32 Scopes = Name.Find(TEXT("::"), ESearchCase::IgnoreCase, ESearchDir::FromEnd);
					if (Scopes != INDEX_NONE) { Name = Name.RightChop(Scopes + 2); }
					if (Name.Equals(Text, ESearchCase::IgnoreCase))
					{
						EnumProperty->GetUnderlyingProperty()->SetIntPropertyValue(Address, Enum->GetValueByIndex(i));
						break;
					}
				}
			}
			return;
		}
	}

	/** One UPROPERTY back into the IR's snake_case JSON shape. */
	TSharedPtr<FJsonValue> CollectProperty(FProperty* Property, void* Address)
	{
		if (FStructProperty* StructProperty = CastField<FStructProperty>(Property))
		{
			if (StructProperty->Struct == TBaseStructure<FLinearColor>::Get())
			{
				const FLinearColor& Color = *static_cast<const FLinearColor*>(Address);
				return MakeNumbers({ Color.R, Color.G, Color.B, Color.A });
			}
			if (StructProperty->Struct == TBaseStructure<FVector2D>::Get())
			{
				const FVector2D& Vector = *static_cast<const FVector2D*>(Address);
				return MakeNumbers({ Vector.X, Vector.Y });
			}
			if (StructProperty->Struct == TBaseStructure<FVector>::Get())
			{
				const FVector& Vector = *static_cast<const FVector*>(Address);
				return MakeNumbers({ Vector.X, Vector.Y, Vector.Z });
			}
			if (StructProperty->Struct == FForgeMindIrRect::StaticStruct())
			{
				const FForgeMindIrRect& Rect = *static_cast<const FForgeMindIrRect*>(Address);
				return MakeNumbers({ Rect.X, Rect.Y, Rect.Width, Rect.Height });
			}
			return TSharedPtr<FJsonValue>();
		}

		if (FArrayProperty* ArrayProperty = CastField<FArrayProperty>(Property))
		{
			FStructProperty* InnerStruct = CastField<FStructProperty>(ArrayProperty->Inner);
			FScriptArrayHelper Helper(ArrayProperty, Address);
			TArray<TSharedPtr<FJsonValue>> Items;
			if (InnerStruct != nullptr && InnerStruct->Struct == TBaseStructure<FVector2D>::Get())
			{
				for (int32 Index = 0; Index < Helper.Num(); ++Index)
				{
					const FVector2D& Vector = *reinterpret_cast<const FVector2D*>(Helper.GetRawPtr(Index));
					Items.Add(MakeNumbers({ Vector.X, Vector.Y }));
				}
			}
			else if (InnerStruct != nullptr && InnerStruct->Struct == FForgeMindIrGradientStop::StaticStruct())
			{
				for (int32 Index = 0; Index < Helper.Num(); ++Index)
				{
					const FForgeMindIrGradientStop& Stop = *reinterpret_cast<const FForgeMindIrGradientStop*>(Helper.GetRawPtr(Index));
					TArray<TSharedPtr<FJsonValue>> Pair;
					Pair.Add(MakeShared<FJsonValueNumber>(Stop.Position));
					Pair.Add(MakeNumbers({ Stop.Color.R, Stop.Color.G, Stop.Color.B, Stop.Color.A }));
					Items.Add(MakeShared<FJsonValueArray>(Pair));
				}
			}
			else if (ArrayProperty->Inner->IsA<FDoubleProperty>())
			{
				TArray<double> Numbers;
				for (int32 Index = 0; Index < Helper.Num(); ++Index)
				{
					Numbers.Add(*reinterpret_cast<const double*>(Helper.GetRawPtr(Index)));
				}
				return MakeNumbers(Numbers);
			}
			return MakeShared<FJsonValueArray>(Items);
		}

		if (FBoolProperty* BoolProperty = CastField<FBoolProperty>(Property))
		{
			return MakeShared<FJsonValueBoolean>(BoolProperty->GetPropertyValue(Address));
		}
		if (FIntProperty* IntProperty = CastField<FIntProperty>(Property))
		{
			return MakeShared<FJsonValueNumber>(IntProperty->GetPropertyValue(Address));
		}
		if (FFloatProperty* FloatProperty = CastField<FFloatProperty>(Property))
		{
			return MakeShared<FJsonValueNumber>(FloatProperty->GetPropertyValue(Address));
		}
		if (FDoubleProperty* DoubleProperty = CastField<FDoubleProperty>(Property))
		{
			return MakeShared<FJsonValueNumber>(DoubleProperty->GetPropertyValue(Address));
		}
		if (FStrProperty* StrProperty = CastField<FStrProperty>(Property))
		{
			return MakeShared<FJsonValueString>(StrProperty->GetPropertyValue(Address));
		}
		if (FSoftObjectProperty* SoftProperty = CastField<FSoftObjectProperty>(Property))
		{
			const FSoftObjectPath Path = SoftProperty->GetPropertyValue(Address).ToSoftObjectPath();
			return MakeShared<FJsonValueString>(Path.ToString());
		}
		if (FEnumProperty* EnumProperty = CastField<FEnumProperty>(Property))
		{
			// UENUM underlying property is a byte for uint8-backed enum classes.
			const FByteProperty* ByteProp = CastField<FByteProperty>(EnumProperty->GetUnderlyingProperty());
			const int64 EnumValue = ByteProp != nullptr
				? static_cast<int64>(ByteProp->GetPropertyValue(Address))
				: static_cast<int64>(*static_cast<const uint8*>(Address));
			FString Name = EnumProperty->GetEnum()->GetNameStringByValue(EnumValue);
			// Enum-class names may come back as "EForgeMindNoiseType::FBM";
			// the IR carries the bare member name the executor validates.
			const int32 Scopes = Name.Find(TEXT("::"), ESearchCase::IgnoreCase, ESearchDir::FromEnd);
			if (Scopes != INDEX_NONE)
			{
				Name = Name.RightChop(Scopes + 2);
			}
			return MakeShared<FJsonValueString>(Name);
		}
		return TSharedPtr<FJsonValue>();
	}
}

UObject* ForgeMindIrStepParams::CreateForOp(const FString& Op)
{
	UClass* Class = nullptr;
	if (Op == TEXT("source"))                    { Class = UForgeMindStepSource::StaticClass(); }
	else if (Op == TEXT("fill_rect"))            { Class = UForgeMindStepFillRect::StaticClass(); }
	else if (Op == TEXT("draw_rect"))            { Class = UForgeMindStepDrawRect::StaticClass(); }
	else if (Op == TEXT("draw_line"))            { Class = UForgeMindStepDrawLine::StaticClass(); }
	else if (Op == TEXT("draw_triangle"))        { Class = UForgeMindStepDrawTriangle::StaticClass(); }
	else if (Op == TEXT("draw_ellipse"))         { Class = UForgeMindStepDrawEllipse::StaticClass(); }
	else if (Op == TEXT("draw_polygon"))         { Class = UForgeMindStepDrawPolygon::StaticClass(); }
	else if (Op == TEXT("gradient"))             { Class = UForgeMindStepGradient::StaticClass(); }
	else if (Op == TEXT("noise"))                { Class = UForgeMindStepNoise::StaticClass(); }
	else if (Op == TEXT("voronoi"))              { Class = UForgeMindStepVoronoi::StaticClass(); }
	else if (Op == TEXT("poisson_scatter"))      { Class = UForgeMindStepPoissonScatter::StaticClass(); }
	else if (Op == TEXT("height_field"))         { Class = UForgeMindStepHeightField::StaticClass(); }
	else if (Op == TEXT("height_to_normal"))     { Class = UForgeMindStepHeightToNormal::StaticClass(); }
	else if (Op == TEXT("channel_pack"))         { Class = UForgeMindStepChannelPack::StaticClass(); }
	else if (Op == TEXT("blend"))                { Class = UForgeMindStepBlend::StaticClass(); }
	else if (Op == TEXT("text"))                 { Class = UForgeMindStepText::StaticClass(); }
	else                                         { Class = UForgeMindStepGeneric::StaticClass(); }

	return Class != nullptr ? NewObject<UObject>(GetTransientPackage(), Class) : nullptr;
}

void ForgeMindIrStepParams::FillFromJson(UObject* Params, const TSharedPtr<FJsonObject>& Step)
{
	if (Params == nullptr || !Step.IsValid())
	{
		return;
	}
	for (TFieldIterator<FProperty> It(Params->GetClass()); It; ++It)
	{
		FProperty* Property = *It;
		const TSharedPtr<FJsonValue> Value = Step->TryGetField(PascalToSnake(Property->GetName()));
		if (Value.IsValid())
		{
			FillProperty(Property, Property->ContainerPtrToValuePtr<void>(Params), Value);
		}
	}
}

TSharedPtr<FJsonObject> ForgeMindIrStepParams::ToJson(const UObject* Params)
{
	if (Params == nullptr)
	{
		return TSharedPtr<FJsonObject>();
	}
	TSharedPtr<FJsonObject> Json = MakeShared<FJsonObject>();
	UObject* Mutable = const_cast<UObject*>(Params);
	for (TFieldIterator<FProperty> It(Mutable->GetClass()); It; ++It)
	{
		FProperty* Property = *It;
		const TSharedPtr<FJsonValue> Value = CollectProperty(
			Property, Property->ContainerPtrToValuePtr<void>(Mutable));
		if (Value.IsValid())
		{
			Json->SetField(PascalToSnake(Property->GetName()), Value);
		}
	}
	return Json;
}
