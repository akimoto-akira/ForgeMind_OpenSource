// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

#include "ForgeMindIrEditorWindow.h"

#include "Dom/JsonObject.h"
#include "DetailsViewArgs.h"
#include "Engine/StaticMesh.h"
#include "Engine/Texture2D.h"
#include "AdvancedPreviewScene.h"
#include "Components/StaticMeshComponent.h"
#include "EditorViewportClient.h"
#include "SEditorViewport.h"
#include "ForgeMindBridgeClient.h"
#include "IR/ForgeMindIRHandler.h"
#include "ForgeMindIrStepParams.h"
#include "Framework/MultiBox/MultiBoxBuilder.h"
#include "Framework/Application/MenuStack.h"
#include "Framework/Application/SlateApplication.h"
#include "IDetailsView.h"
#include "InputCoreTypes.h"
#include "Layout/Geometry.h"
#include "Layout/WidgetPath.h"
#include "Modules/ModuleManager.h"
#include "PropertyEditorModule.h"
#include "Styling/CoreStyle.h"
#include "Styling/SlateBrush.h"
#include "Textures/SlateIcon.h"
#include "UObject/UObjectGlobals.h"
#include "Widgets/DeclarativeSyntaxSupport.h"
#include "Widgets/Images/SImage.h"
#include "Widgets/Input/SButton.h"
#include "Widgets/Layout/SBorder.h"
#include "Widgets/Layout/SBox.h"
#include "Widgets/Layout/SScrollBox.h"
#include "Widgets/Layout/SSpacer.h"
#include "Widgets/Layout/SSplitter.h"
#include "Widgets/SBoxPanel.h"
#include "Widgets/SCompoundWidget.h"
#include "Widgets/SWindow.h"
#include "Widgets/Text/STextBlock.h"
#include "Widgets/Views/SListView.h"
#include "Widgets/Views/STableRow.h"

#define LOCTEXT_NAMESPACE "ForgeMindIrEditorWindow"

namespace
{
	/** One pipeline step as shown in the step list. */
	struct FIrStepItem
	{
		FString StepId;
		FString Op;
		FString Name;
		TSharedPtr<FJsonObject> Fields;
	};

	const TCHAR* DomainTitle(const FString& Domain)
	{
		if (Domain == TEXT("imaging"))   { return TEXT("Image"); }
		if (Domain == TEXT("modeling"))  { return TEXT("Modeling"); }
		if (Domain == TEXT("character")) { return TEXT("Character"); }
		return TEXT("Unknown");
	}

	/** Editor-state pipeline steps (ir_list_steps); ids are synthesized when absent. */
	TArray<TSharedPtr<FIrStepItem>> ReadSteps(const FString& AssetPath, const FString& Domain, FString& OutError)
	{
		TArray<TSharedPtr<FIrStepItem>> Steps;

		FForgeMindBridgeClient* Client = FForgeMindBridgeClient::ActiveInstance();
		if (Client == nullptr)
		{
			OutError = TEXT("Bridge client is not running");
			return Steps;
		}

		TSharedPtr<FJsonObject> Payload = MakeShared<FJsonObject>();
		Payload->SetStringField(TEXT("path"), AssetPath);
		Payload->SetStringField(TEXT("domain"), Domain);
		const TSharedPtr<FJsonObject> Response = Client->HandleIrListSteps(Payload);
		if (!Response.IsValid() || !Response->HasField(TEXT("found")))
		{
			OutError = TEXT("ir_list_steps returned no result");
			return Steps;
		}
		if (!Response->GetBoolField(TEXT("found")))
		{
			Response->TryGetStringField(TEXT("reason"), OutError);
			if (OutError.IsEmpty())
			{
				OutError = TEXT("No editor-state snapshot for this asset");
			}
			return Steps;
		}

		const TArray<TSharedPtr<FJsonValue>>* RawSteps = nullptr;
		Response->TryGetArrayField(TEXT("steps"), RawSteps);
		if (RawSteps == nullptr)
		{
			return Steps;
		}

		for (int32 Index = 0; Index < RawSteps->Num(); ++Index)
		{
			const TSharedPtr<FJsonObject> Step = (*RawSteps)[Index]->AsObject();
			if (!Step.IsValid())
			{
				continue;
			}
			TSharedPtr<FIrStepItem> Item = MakeShared<FIrStepItem>();
			Item->Fields = Step;
			if (!Step->TryGetStringField(TEXT("stepId"), Item->StepId) || Item->StepId.IsEmpty())
			{
				// Same convention the bridge uses: step-<1-based index>.
				Item->StepId = FString::Printf(TEXT("step-%d"), Index + 1);
			}
			Step->TryGetStringField(TEXT("op"), Item->Op);
			Step->TryGetStringField(TEXT("name"), Item->Name);
			Steps.Add(Item);
		}
		return Steps;
	}

	/** Shortest readable form of a number, shared by the read-only value rows. */
	FString NumberText(const double Number)
	{
		if (FMath::IsNearlyEqual(Number, FMath::RoundToDouble(Number)))
		{
			return FString::Printf(TEXT("%lld"), static_cast<long long>(FMath::RoundToDouble(Number)));
		}
		return FString::Printf(TEXT("%.4f"), Number);
	}

	/** Compact JSON text for the parameters that get no typed control (§7.3). */
	FString JsonToText(const TSharedPtr<FJsonValue>& Value)
	{
		if (!Value.IsValid())
		{
			return TEXT("null");
		}
		switch (Value->Type)
		{
		case EJson::Number:
			return NumberText(Value->AsNumber());
		case EJson::Boolean:
			return Value->AsBool() ? TEXT("true") : TEXT("false");
		case EJson::String:
			return Value->AsString();
		case EJson::Array:
		{
			FString Text = TEXT("[");
			const TArray<TSharedPtr<FJsonValue>>& Items = Value->AsArray();
			for (int32 Index = 0; Index < Items.Num(); ++Index)
			{
				if (Index > 0)
				{
					Text += TEXT(", ");
				}
				Text += JsonToText(Items[Index]);
			}
			return Text + TEXT("]");
		}
		case EJson::Object:
		{
			FString Text = TEXT("{");
			bool bFirst = true;
			for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Value->AsObject()->Values)
			{
				if (!bFirst)
				{
					Text += TEXT(", ");
				}
				bFirst = false;
				Text += Pair.Key + TEXT(": ") + JsonToText(Pair.Value);
			}
			return Text + TEXT("}");
		}
		default:
			return TEXT("null");
		}
	}

	/**
	 * Values compare with a tolerance: the schema holds floats, the snapshot
	 * holds doubles, so an untouched colour must not look edited.
	 */
	bool JsonValuesEqual(const TSharedPtr<FJsonValue>& Left, const TSharedPtr<FJsonValue>& Right)
	{
		if (!Left.IsValid() || !Right.IsValid())
		{
			return Left.IsValid() == Right.IsValid();
		}
		if (Left->Type != Right->Type)
		{
			return false;
		}
		switch (Left->Type)
		{
		case EJson::Number:
		{
			const double A = Left->AsNumber();
			const double B = Right->AsNumber();
			return FMath::Abs(A - B) <= 1e-4 * FMath::Max(1.0, FMath::Max(FMath::Abs(A), FMath::Abs(B)));
		}
		case EJson::Boolean:
			return Left->AsBool() == Right->AsBool();
		case EJson::String:
			return Left->AsString() == Right->AsString();
		case EJson::Array:
		{
			const TArray<TSharedPtr<FJsonValue>>& LeftItems = Left->AsArray();
			const TArray<TSharedPtr<FJsonValue>>& RightItems = Right->AsArray();
			if (LeftItems.Num() != RightItems.Num())
			{
				return false;
			}
			for (int32 Index = 0; Index < LeftItems.Num(); ++Index)
			{
				if (!JsonValuesEqual(LeftItems[Index], RightItems[Index]))
				{
					return false;
				}
			}
			return true;
		}
		default:
			return JsonToText(Left) == JsonToText(Right);
		}
	}

	/** The command vocabulary the panel can append (contract 7.9: domain adapter). */
	const TArray<FString>& AvailableOps(const FString& Domain)
	{
		static const TArray<FString> ImagingOps = {
			TEXT("source"), TEXT("fill_rect"), TEXT("draw_rect"), TEXT("draw_line"),
			TEXT("draw_triangle"), TEXT("draw_ellipse"), TEXT("draw_polygon"),
			TEXT("gradient"), TEXT("noise"), TEXT("voronoi"), TEXT("poisson_scatter"),
			TEXT("height_field"), TEXT("height_to_normal"), TEXT("channel_pack"),
			TEXT("blend"), TEXT("text"), TEXT("map"),
		};
		static const TArray<FString> ModelingOps = {
			TEXT("box"), TEXT("cylinder"), TEXT("cone"), TEXT("sphere"),
			TEXT("icosphere"), TEXT("torus"), TEXT("pipe"), TEXT("revolve"),
			TEXT("extrude2d"), TEXT("loft"), TEXT("sheet"), TEXT("gear"),
			TEXT("arc_tube"), TEXT("tube"), TEXT("thread"), TEXT("text3d"),
			TEXT("extrude"), TEXT("bevel"), TEXT("inset"), TEXT("array"),
			TEXT("radial"), TEXT("mirror"), TEXT("move"), TEXT("rot"),
			TEXT("scale"), TEXT("align"), TEXT("add"), TEXT("cut"),
			TEXT("intersect"), TEXT("unwrap"), TEXT("tangents"), TEXT("smooth"),
			TEXT("remesh"), TEXT("decimate"), TEXT("bisect"), TEXT("deform"),
			TEXT("subsurf"), TEXT("shell"), TEXT("vcolor"), TEXT("mat"),
			TEXT("color"), TEXT("units"), TEXT("group"), TEXT("inst"), TEXT("del"),
			TEXT("bezier"), TEXT("nurbs"), TEXT("sweep"),
		};
		return Domain == TEXT("modeling") ? ModelingOps : ImagingOps;
	}

	TArray<TSharedPtr<FJsonValue>> Vec(const TArray<double>& Numbers)
	{
		TArray<TSharedPtr<FJsonValue>> Values;
		for (const double Number : Numbers)
		{
			Values.Add(MakeShared<FJsonValueNumber>(Number));
		}
		return Values;
	}

	TArray<TSharedPtr<FJsonValue>> Points(const TArray<TArray<double>>& List)
	{
		TArray<TSharedPtr<FJsonValue>> Values;
		for (const TArray<double>& Point : List)
		{
			Values.Add(MakeShared<FJsonValueArray>(Vec(Point)));
		}
		return Values;
	}

	/**
	 * Starting parameters for one appended command. Layer-taking commands
	 * (height_field / height_to_normal / blend / map) point at the layer that
	 * already exists, so an appended step can run without further typing.
	 */
	/** Starting parameters for one modeling command (empty uses executor defaults). */
	TSharedPtr<FJsonObject> DefaultModelingParamsFor(const FString& Op, const FString& PriorPart)
	{
		TSharedPtr<FJsonObject> Params = MakeShared<FJsonObject>();
		const FString On = PriorPart.IsEmpty() ? TEXT("Base") : PriorPart;
		if (Op == TEXT("box"))
		{
			Params->SetArrayField(TEXT("size"), Vec({ 100.0, 100.0, 100.0 }));
			Params->SetStringField(TEXT("name"), TEXT("Box"));
		}
		else if (Op == TEXT("cylinder"))
		{
			Params->SetNumberField(TEXT("radius"), 30.0);
			Params->SetNumberField(TEXT("height"), 100.0);
			Params->SetNumberField(TEXT("segments"), 32.0);
			Params->SetStringField(TEXT("axis"), TEXT("z"));
			Params->SetStringField(TEXT("name"), TEXT("Cylinder"));
		}
		else if (Op == TEXT("cone"))
		{
			Params->SetNumberField(TEXT("r0"), 30.0);
			Params->SetNumberField(TEXT("r1"), 0.0);
			Params->SetNumberField(TEXT("height"), 100.0);
			Params->SetStringField(TEXT("name"), TEXT("Cone"));
		}
		else if (Op == TEXT("sphere") || Op == TEXT("icosphere"))
		{
			Params->SetNumberField(TEXT("radius"), 30.0);
			Params->SetStringField(TEXT("name"), Op);
		}
		else if (Op == TEXT("bevel"))
		{
			Params->SetStringField(TEXT("edges"), TEXT("all"));
			Params->SetNumberField(TEXT("width"), 2.0);
			Params->SetNumberField(TEXT("segments"), 1.0);
			Params->SetStringField(TEXT("on"), On);
		}
		else if (Op == TEXT("inset"))
		{
			Params->SetStringField(TEXT("faces"), TEXT("top"));
			Params->SetNumberField(TEXT("amount"), 2.0);
			Params->SetStringField(TEXT("on"), On);
		}
		else if (Op == TEXT("array"))
		{
			Params->SetNumberField(TEXT("count"), 3.0);
			Params->SetArrayField(TEXT("step"), Vec({ 120.0, 0.0, 0.0 }));
			Params->SetStringField(TEXT("on"), On);
		}
		else if (Op == TEXT("radial") || Op == TEXT("mirror"))
		{
			Params->SetNumberField(TEXT("count"), 4.0);
			Params->SetNumberField(TEXT("radius"), 100.0);
			Params->SetStringField(TEXT("axis"), TEXT("z"));
			Params->SetStringField(TEXT("on"), On);
		}
		else if (Op == TEXT("move") || Op == TEXT("rot") || Op == TEXT("scale"))
		{
			Params->SetArrayField(TEXT("step"), Vec({ 10.0, 0.0, 0.0 }));
			Params->SetStringField(TEXT("on"), On);
		}
		else if (Op == TEXT("cut") || Op == TEXT("add") || Op == TEXT("intersect"))
		{
			Params->SetStringField(TEXT("target"), TEXT("Tool"));
			Params->SetStringField(TEXT("on"), On);
		}
		else if (Op == TEXT("mat") || Op == TEXT("color"))
		{
			Params->SetArrayField(TEXT("color"), Vec({ 0.6, 0.6, 0.6, 1.0 }));
			Params->SetStringField(TEXT("name"), TEXT("style"));
			Params->SetStringField(TEXT("on"), On);
		}
		else if (Op == TEXT("units"))
		{
			Params->SetStringField(TEXT("unit"), TEXT("cm"));
		}
		else if (Op == TEXT("group"))
		{
			Params->SetStringField(TEXT("path"), TEXT("root"));
		}
		else if (Op == TEXT("del"))
		{
			Params->SetStringField(TEXT("name"), On);
		}
		return Params;
	}

	TSharedPtr<FJsonObject> DefaultParamsFor(const FString& Domain, const FString& Op,
		const FString& PriorLayer, const FString& AssetPath, const FString& SourceHash)
	{
		if (Domain == TEXT("modeling"))
		{
			return DefaultModelingParamsFor(Op, PriorLayer);
		}
		TSharedPtr<FJsonObject> Params = MakeShared<FJsonObject>();
		// "One"/"Zero" are executor constants that always resolve; a named layer
		// reference only works when that layer already exists in the pipeline.
		const FString Reference = PriorLayer.IsEmpty() ? TEXT("One") : PriorLayer;

		if (Op == TEXT("source"))
		{
			// Reference the edited asset itself: it is a real UTexture2D with a
			// known pixel hash, so the appended step executes immediately.
			Params->SetStringField(TEXT("path"), AssetPath);
			Params->SetStringField(TEXT("source_hash"), SourceHash);
			Params->SetArrayField(TEXT("position"), Vec({ 0.0, 0.0 }));
			Params->SetNumberField(TEXT("scale"), 1.0);
		}
		else if (Op == TEXT("fill_rect"))
		{
			Params->SetArrayField(TEXT("rect"), Vec({ 0.0, 0.0, 512.0, 512.0 }));
			Params->SetArrayField(TEXT("color"), Vec({ 0.5, 0.5, 0.5, 1.0 }));
		}
		else if (Op == TEXT("draw_rect"))
		{
			Params->SetArrayField(TEXT("rect"), Vec({ 96.0, 96.0, 416.0, 416.0 }));
			Params->SetArrayField(TEXT("color"), Vec({ 1.0, 1.0, 1.0, 1.0 }));
			Params->SetNumberField(TEXT("thickness"), 2.0);
		}
		else if (Op == TEXT("draw_line"))
		{
			Params->SetArrayField(TEXT("from"), Vec({ 32.0, 32.0 }));
			Params->SetArrayField(TEXT("to"), Vec({ 480.0, 480.0 }));
			Params->SetArrayField(TEXT("color"), Vec({ 1.0, 0.0, 0.0, 1.0 }));
			Params->SetNumberField(TEXT("thickness"), 4.0);
		}
		else if (Op == TEXT("draw_triangle"))
		{
			Params->SetArrayField(TEXT("points"), Points({ { 256.0, 64.0 }, { 64.0, 448.0 }, { 448.0, 448.0 } }));
			Params->SetArrayField(TEXT("color"), Vec({ 0.2, 0.8, 0.2, 1.0 }));
		}
		else if (Op == TEXT("draw_ellipse"))
		{
			Params->SetArrayField(TEXT("center"), Vec({ 256.0, 256.0 }));
			Params->SetArrayField(TEXT("radius"), Vec({ 160.0, 96.0 }));
			Params->SetNumberField(TEXT("segments"), 64.0);
			Params->SetArrayField(TEXT("color"), Vec({ 0.0, 0.4, 1.0, 1.0 }));
			Params->SetBoolField(TEXT("fill"), true);
		}
		else if (Op == TEXT("draw_polygon"))
		{
			Params->SetArrayField(TEXT("points"), Points({
				{ 64.0, 64.0 }, { 448.0, 64.0 }, { 320.0, 256.0 }, { 448.0, 448.0 }, { 64.0, 448.0 } }));
			Params->SetArrayField(TEXT("color"), Vec({ 0.8, 0.8, 0.2, 1.0 }));
			Params->SetBoolField(TEXT("fill"), true);
		}
		else if (Op == TEXT("gradient"))
		{
			Params->SetStringField(TEXT("type"), TEXT("Linear"));
			Params->SetArrayField(TEXT("from"), Vec({ 0.0, 0.0 }));
			Params->SetArrayField(TEXT("to"), Vec({ 1.0, 0.0 }));
			// stops: [[position, [r,g,b,a]], ...]
			TArray<TSharedPtr<FJsonValue>> Stop0;
			Stop0.Add(MakeShared<FJsonValueNumber>(0.0));
			Stop0.Add(MakeShared<FJsonValueArray>(Vec({ 0.0, 0.0, 0.0, 1.0 })));
			TArray<TSharedPtr<FJsonValue>> Stop1;
			Stop1.Add(MakeShared<FJsonValueNumber>(1.0));
			Stop1.Add(MakeShared<FJsonValueArray>(Vec({ 1.0, 1.0, 1.0, 1.0 })));
			TArray<TSharedPtr<FJsonValue>> Stops;
			Stops.Add(MakeShared<FJsonValueArray>(Stop0));
			Stops.Add(MakeShared<FJsonValueArray>(Stop1));
			Params->SetArrayField(TEXT("stops"), Stops);
		}
		else if (Op == TEXT("noise"))
		{
			Params->SetStringField(TEXT("type"), TEXT("FBM"));
			Params->SetNumberField(TEXT("seed"), 1.0);
			Params->SetNumberField(TEXT("scale"), 0.08);
			Params->SetNumberField(TEXT("octaves"), 3.0);
		}
		else if (Op == TEXT("voronoi"))
		{
			Params->SetNumberField(TEXT("seed"), 1.0);
			Params->SetNumberField(TEXT("scale"), 0.05);
			Params->SetStringField(TEXT("feature"), TEXT("F1"));
		}
		else if (Op == TEXT("poisson_scatter"))
		{
			Params->SetNumberField(TEXT("count"), 64.0);
			Params->SetNumberField(TEXT("seed"), 1.0);
			Params->SetArrayField(TEXT("radius_range"), Vec({ 8.0, 22.0 }));
			Params->SetArrayField(TEXT("aspect_range"), Vec({ 1.0, 1.0 }));
			Params->SetStringField(TEXT("shape"), TEXT("Circle"));
		}
		else if (Op == TEXT("height_field"))
		{
			Params->SetStringField(TEXT("source"), Reference);
			Params->SetStringField(TEXT("profile"), TEXT("Dome"));
			Params->SetNumberField(TEXT("edge_falloff"), 0.35);
		}
		else if (Op == TEXT("height_to_normal"))
		{
			Params->SetStringField(TEXT("source"), Reference);
			Params->SetNumberField(TEXT("strength"), 0.65);
		}
		else if (Op == TEXT("channel_pack"))
		{
			Params->SetStringField(TEXT("r"), Reference);
			Params->SetStringField(TEXT("g"), TEXT("One"));
			Params->SetStringField(TEXT("b"), TEXT("One"));
			Params->SetStringField(TEXT("a"), TEXT("One"));
		}
		else if (Op == TEXT("blend"))
		{
			Params->SetStringField(TEXT("base"), Reference);
			Params->SetStringField(TEXT("layer"), Reference);
			Params->SetStringField(TEXT("mask"), Reference);
			Params->SetStringField(TEXT("blend_mode"), TEXT("Multiply"));
			Params->SetNumberField(TEXT("opacity"), 0.35);
		}
		else if (Op == TEXT("text"))
		{
			Params->SetStringField(TEXT("text"), TEXT("FORGEMIND"));
			Params->SetStringField(TEXT("font_path"), TEXT("/Engine/EngineFonts/Roboto"));
			Params->SetStringField(TEXT("font_hash"), TEXT("sha256:8bf6b2a94e06b44a8e775d0c5cd88f80fababc45c7b69d2b4e7348e22a32d349"));
			Params->SetNumberField(TEXT("size"), 48.0);
			Params->SetArrayField(TEXT("color"), Vec({ 1.0, 1.0, 1.0, 1.0 }));
			Params->SetArrayField(TEXT("position"), Vec({ 0.0, 0.0 }));
		}
		else if (Op == TEXT("map"))
		{
			Params->SetStringField(TEXT("role"), TEXT("BaseColor"));
			Params->SetStringField(TEXT("source"), Reference);
			Params->SetBoolField(TEXT("srgb"), true);
			Params->SetStringField(TEXT("suffix"), TEXT("_D"));
		}
		return Params;
	}
}

/**
 * Real-time 3D preview viewport for modeling assets. Built on the engine's
 * SEditorViewport / FEditorViewportClient + FPreviewScene skeleton - the same
 * foundation used by the engine's Static Mesh Editor - so the model can be
 * orbited, zoomed and inspected directly inside the instruction editor.
 */
class FForgeMindMeshPreviewViewport : public SEditorViewport
{
public:
	SLATE_BEGIN_ARGS(FForgeMindMeshPreviewViewport) {}
	SLATE_END_ARGS()

	void Construct(const FArguments& /*InArgs*/)
	{
		// Match the global editor feature level, as the Static Mesh Editor does.
		if (GEditor != nullptr && PreviewScene.GetWorld() != nullptr)
		{
			PreviewScene.GetWorld()->ChangeFeatureLevel(GEditor->DefaultWorldFeatureLevel);
		}
		SEditorViewport::Construct(SEditorViewport::FArguments());
	}

	void SetMesh(const FString& AssetPath)
	{
		CurrentAssetPath = AssetPath;
		if (MeshComponent != nullptr)
		{
			PreviewScene.RemoveComponent(MeshComponent);
			MeshComponent = nullptr;
		}
		UStaticMesh* Mesh = LoadObject<UStaticMesh>(nullptr, *AssetPath);
		if (Mesh != nullptr)
		{
			// Same floor placement as SStaticMeshEditorViewport: rest the floor
			// under the mesh's extended bounds.
			const FBoxSphereBounds ExtendedBounds = Mesh->GetExtendedBounds();
			PreviewScene.SetFloorOffset(-ExtendedBounds.Origin.Z + ExtendedBounds.BoxExtent.Z);
			MeshComponent = NewObject<UStaticMeshComponent>();
			MeshComponent->SetStaticMesh(Mesh);
			PreviewScene.AddComponent(MeshComponent, FTransform::Identity);
			// Only frame the camera once on first open. Parameter edits rebuild
			// the preview component and must leave the user's view untouched.
			if (!bCameraInitialized && Client.IsValid())
			{
				const FBoxSphereBounds Bounds = Mesh->GetBounds();
				const double Radius = FMath::Max(Bounds.SphereRadius, 1.0);
				const FVector Center(Bounds.Origin);
				const FVector Loc = Center + FVector(-Radius * 2.2, Radius * 2.2, Radius * 1.1);
				Client->SetViewLocation(Loc);
				Client->SetViewRotation((Center - Loc).Rotation());
				bCameraInitialized = true;
			}
		}
		if (Client.IsValid())
		{
			Client->Invalidate();
		}
	}

protected:
	virtual TSharedRef<FEditorViewportClient> MakeEditorViewportClient() override
	{
		TSharedRef<FEditorViewportClient> ViewportClient = MakeShared<FEditorViewportClient>(
			nullptr, &PreviewScene, TWeakPtr<SEditorViewport>(StaticCastSharedRef<SEditorViewport>(AsShared())));
		ViewportClient->SetViewMode(VMI_Lit);
		ViewportClient->EngineShowFlags.SetGrid(true);
		ViewportClient->bUsingOrbitCamera = false;
		ViewportClient->ViewFOV = 60.f;
		ViewportClient->SetRealtime(true);
		return ViewportClient;
	}

private:
	FAdvancedPreviewScene PreviewScene { FPreviewScene::ConstructionValues() };
	UStaticMeshComponent* MeshComponent = nullptr;
	FString CurrentAssetPath;
	bool bCameraInitialized = false;
};

/** The shared instruction-level editor panel (contract section 7.5). */
class SForgeMindIrEditor : public SCompoundWidget
{
public:
	SLATE_BEGIN_ARGS(SForgeMindIrEditor) {}
		SLATE_ARGUMENT(FString, Domain)
		SLATE_ARGUMENT(FString, AssetPath)
		SLATE_ARGUMENT(FString, Snapshot)
	SLATE_END_ARGS()

	void Construct(const FArguments& InArgs)
	{
		Domain = InArgs._Domain;
		AssetPath = InArgs._AssetPath;
		Snapshot = InArgs._Snapshot;

		ChildSlot
		[
			SNew(SVerticalBox)

			// Header: what this panel is bound to.
			+ SVerticalBox::Slot()
			.AutoHeight()
			.Padding(10.f, 8.f)
			[
				SNew(STextBlock)
				.Text(FText::FromString(FString::Printf(TEXT("%s  -  %s"),
					DomainTitle(Domain), *AssetPath)))
			]

			+ SVerticalBox::Slot()
			.FillHeight(1.f)
			.Padding(6.f, 0.f)
			[
				BuildBody()
			]

			// Status bar: last command result / refusal reason.
			+ SVerticalBox::Slot()
			.AutoHeight()
			.Padding(10.f, 6.f)
			[
				SNew(STextBlock)
				.Text_Lambda([this]()
				{
					return FText::FromString(StatusText);
				})
			]
		];

		Refresh();
	}

	virtual ~SForgeMindIrEditor() override
	{
		if (ParamsObject != nullptr)
		{
			ParamsObject->RemoveFromRoot();
			ParamsObject = nullptr;
		}
	}

private:
	TSharedRef<SWidget> BuildBody()
	{
		return SNew(SSplitter)
			+ SSplitter::Slot()
			.Value(0.20f)
			[
				// Left: the available command vocabulary.
				SNew(SBorder)
				.Padding(6.f)
				[
					SNew(SVerticalBox)
					+ SVerticalBox::Slot()
					.AutoHeight()
					.Padding(0.f, 0.f, 0.f, 6.f)
					[
						SNew(STextBlock).Text(LOCTEXT("AvailableCommands", "Available Commands"))
					]
					+ SVerticalBox::Slot()
					.FillHeight(1.f)
					[
						SNew(SScrollBox)
						+ SScrollBox::Slot()
						[
							BuildCommandList()
						]
					]
				]
			]

			+ SSplitter::Slot()
			.Value(0.44f)
			[
				// Middle: fills the whole slot; imaging shows the decoded
				// texture, modeling hosts the real-time 3D viewport.
				SNew(SBorder)
				.Padding(6.f)
				[
					SAssignNew(PreviewBox, SBox)
					[
						SNew(SSpacer)
					]
				]
			]

			+ SSplitter::Slot()
			.Value(0.36f)
			[
				// Right: applied commands and the selected step's parameters.
				SNew(SBorder)
				.Padding(6.f)
				[
					BuildAppliedCommandsColumn()
				]
			];
	}

	TSharedRef<SWidget> BuildAppliedCommandsColumn()
	{
		TSharedRef<SWidget> StepListWidget = SAssignNew(StepListView, SListView<TSharedPtr<FIrStepItem>>)
			.ListItemsSource(&Steps)
			.SelectionMode(ESelectionMode::Single)
			.OnGenerateRow(this, &SForgeMindIrEditor::OnGenerateStepRow)
			.OnSelectionChanged(this, &SForgeMindIrEditor::OnStepSelected);

		TSharedRef<SVerticalBox> Column = SNew(SVerticalBox)
			+ SVerticalBox::Slot()
			.AutoHeight()
			.Padding(0.f, 0.f, 0.f, 6.f)
			[
				// Every step stored in the snapshot counts, including the
				// ones a DSL import wrote before this panel was opened.
				SNew(STextBlock)
				.Text_Lambda([this]()
				{
					return FText::FromString(FString::Printf(TEXT("Applied Commands (%d)"), Steps.Num()));
				})
			];

		// Same layout as the image instruction editor: fixed-height step list
		// above a details view for editing the selected step's parameters.
		Column->AddSlot()
			.AutoHeight()
			[
				SNew(SBox)
				.HeightOverride(170.f)
				[
					StepListWidget
				]
			];
		Column->AddSlot()
			.FillHeight(1.f)
			.Padding(0.f, 6.f, 0.f, 0.f)
			[
				BuildParamsPanel()
			];
		return Column;
	}

	/**
	 * The parameter area is an engine details view bound to a transient schema
	 * object (ForgeMindIrStepParams), so every parameter gets the engine's own
	 * widget for its type (contract 7.3).
	 */
	TSharedRef<SWidget> BuildParamsPanel()
	{
		FPropertyEditorModule& PropertyEditorModule =
			FModuleManager::LoadModuleChecked<FPropertyEditorModule>(TEXT("PropertyEditor"));

		FDetailsViewArgs Args;
		Args.bHideSelectionTip = true;
		Args.bAllowSearch = false;
		Args.bShowOptions = false;
		Args.bShowModifiedPropertiesOption = false;
		Args.NameAreaSettings = FDetailsViewArgs::HideNameArea;

		TSharedRef<IDetailsView> View = PropertyEditorModule.CreateDetailView(Args);
		// Live preview: the panel polls the schema object in Tick while a value
		// is dragged, and this delegate forces one last write when the widget
		// reports the edit as finished.
		View->OnFinishedChangingProperties().AddLambda([this](const FPropertyChangedEvent& /*Event*/)
		{
			ApplyEditedParams(/*bSave=*/true);
			FlushLiveSave();
		});
		ParamsView = View;

		return SNew(SVerticalBox)
			+ SVerticalBox::Slot()
			.FillHeight(1.f)
			[
				View
			]
			+ SVerticalBox::Slot()
			.AutoHeight()
			.Padding(0.f, 6.f, 0.f, 0.f)
			[
				SNew(SHorizontalBox)
				+ SHorizontalBox::Slot()
				.AutoWidth()
				[
					SNew(SButton)
					.Content()
					[
						SNew(STextBlock).Text(LOCTEXT("Remove", "Remove Step"))
					]
					.OnClicked_Lambda([this]()
					{
						OnRemoveCommand();
						return FReply::Handled();
					})
				]
				+ SHorizontalBox::Slot()
				.AutoWidth()
				.Padding(8.f, 0.f, 0.f, 0.f)
				[
					SNew(SButton)
					.Content()
					[
						SNew(STextBlock).Text(LOCTEXT("Refresh", "Refresh"))
					]
					.OnClicked_Lambda([this]()
					{
						Refresh();
						return FReply::Handled();
					})
				]
			];
	}

	/** One button per appendable command. */
	TSharedRef<SWidget> BuildCommandList()
	{
		TSharedRef<SVerticalBox> List = SNew(SVerticalBox);
		for (const FString& Op : AvailableOps(Domain))
		{
			List->AddSlot()
				.AutoHeight()
				.Padding(0.f, 2.f)
				[
					SNew(SButton)
					.Content()
					[
						SNew(STextBlock).Text(FText::FromString(Op))
					]
					.OnClicked_Lambda([this, Op]()
					{
						OnAddCommand(Op);
						return FReply::Handled();
					})
				];
		}
		return List;
	}

	/** Appends one command through ir_add_step (contract 7.1). */
	void OnAddCommand(const FString& Op)
	{
		FForgeMindBridgeClient* Client = FForgeMindBridgeClient::ActiveInstance();
		if (Client == nullptr)
		{
			StatusText = TEXT("Bridge client is not running");
			return;
		}

		// Reference the newest existing step so layer-taking commands resolve.
		FString PriorLayer;
		for (int32 Index = Steps.Num() - 1; Index >= 0; --Index)
		{
			if (!Steps[Index]->Name.IsEmpty())
			{
				PriorLayer = Steps[Index]->Name;
				break;
			}
		}

		// A Source step needs a real texture + its pixel hash. The edited asset
		// itself qualifies, so the appended step executes on the first click.
		FString SourceHash;
		if (UTexture2D* SourceTexture = Cast<UTexture2D>(ForgeMindIR::LoadAsset(AssetPath)))
		{
			SourceHash = TEXT("sha256:") + ForgeMindIR::ComputeTextureSourceHash(SourceTexture);
		}

		TSharedPtr<FJsonObject> Payload = MakeShared<FJsonObject>();
		Payload->SetStringField(TEXT("path"), AssetPath);
		Payload->SetStringField(TEXT("domain"), Domain);
		Payload->SetStringField(TEXT("op"), Op);
		Payload->SetStringField(TEXT("name"), FString::Printf(TEXT("%s_%d"), *Op, Steps.Num() + 1));
		Payload->SetObjectField(TEXT("params"), DefaultParamsFor(Domain, Op, PriorLayer, AssetPath, SourceHash));

		const TSharedPtr<FJsonObject> Response = Client->HandleIrAddStep(Payload);
		const bool bAdded = Response.IsValid()
			&& (!Response->HasField(TEXT("added")) || Response->GetBoolField(TEXT("added")));

		Refresh();
		if (bAdded)
		{
			// Keep the newly appended command in view.
			if (StepListView.IsValid() && Steps.Num() > 0)
			{
				StepListView->SetSelection(Steps.Last());
			}
			StatusText = FString::Printf(TEXT("Added %s"), *Op);
			return;
		}
		FString Reason;
		if (Response.IsValid())
		{
			Response->TryGetStringField(TEXT("reason"), Reason);
		}
		StatusText = Reason.IsEmpty() ? FString::Printf(TEXT("Rejected: %s"), *Op) : Reason;
	}

	/** Removes the selected step through ir_remove_step. */
	void OnRemoveCommand()
	{
		if (!SelectedStep.IsValid())
		{
			return;
		}
		FForgeMindBridgeClient* Client = FForgeMindBridgeClient::ActiveInstance();
		if (Client == nullptr)
		{
			StatusText = TEXT("Bridge client is not running");
			return;
		}

		const FString StepId = SelectedStep->StepId;
		TSharedPtr<FJsonObject> Payload = MakeShared<FJsonObject>();
		Payload->SetStringField(TEXT("path"), AssetPath);
		Payload->SetStringField(TEXT("domain"), Domain);
		Payload->SetStringField(TEXT("stepId"), StepId);
		const TSharedPtr<FJsonObject> Response = Client->HandleIrRemoveStep(Payload);
		const bool bRemoved = Response.IsValid()
			&& (!Response->HasField(TEXT("removed")) || Response->GetBoolField(TEXT("removed")));

		Refresh();
		if (bRemoved)
		{
			StatusText = FString::Printf(TEXT("Removed %s"), *StepId);
			return;
		}
		FString Reason;
		if (Response.IsValid())
		{
			Response->TryGetStringField(TEXT("reason"), Reason);
		}
		StatusText = Reason.IsEmpty() ? FString::Printf(TEXT("Rejected removing %s"), *StepId) : Reason;
	}

	TSharedRef<ITableRow> OnGenerateStepRow(TSharedPtr<FIrStepItem> Item,
		const TSharedRef<STableViewBase>& OwnerTable)
	{
		const FString Label = Item->Name.IsEmpty()
			? FString::Printf(TEXT("%s  %s"), *Item->StepId, *Item->Op)
			: FString::Printf(TEXT("%s  %s (%s)"), *Item->StepId, *Item->Op, *Item->Name);
		return SNew(STableRow<TSharedPtr<FIrStepItem>>, OwnerTable)
			[
				SNew(SBorder)
				.BorderImage(FCoreStyle::Get().GetBrush(TEXT("NoBorder")))
				.Padding(0.f)
				.OnMouseButtonDown_Lambda([this, Item](const FGeometry&, const FPointerEvent& Event)
				{
					if (Event.GetEffectingButton() != EKeys::RightMouseButton)
					{
						return FReply::Unhandled();
					}
					if (StepListView.IsValid())
					{
						StepListView->SetSelection(Item);
					}
					OpenStepContextMenu(Item);
					return FReply::Handled();
				})
				[
					SNew(STextBlock).Text(FText::FromString(Label))
				]
			];
	}

	/** Reorder menu for one step: to top / up / down / to bottom. */
	void OpenStepContextMenu(const TSharedPtr<FIrStepItem>& Item)
	{
		const int32 Index = Steps.IndexOfByKey(Item);
		if (Index == INDEX_NONE)
		{
			return;
		}
		const int32 LastIndex = Steps.Num() - 1;

		FMenuBuilder MenuBuilder(true, nullptr);
		MenuBuilder.BeginSection(TEXT("ForgeMindStepOrder"), LOCTEXT("StepOrder", "Step Order"));
		MenuBuilder.AddMenuEntry(
			LOCTEXT("MoveStepTop", "Move to Top"), FText::GetEmpty(), FSlateIcon(),
			FUIAction(
				FExecuteAction::CreateSP(this, &SForgeMindIrEditor::MoveStepTo, Item, 0),
				FCanExecuteAction::CreateLambda([Index]() { return Index > 0; })));
		MenuBuilder.AddMenuEntry(
			LOCTEXT("MoveStepUp", "Move Up"), FText::GetEmpty(), FSlateIcon(),
			FUIAction(
				FExecuteAction::CreateSP(this, &SForgeMindIrEditor::MoveStepTo, Item, Index - 1),
				FCanExecuteAction::CreateLambda([Index]() { return Index > 0; })));
		MenuBuilder.AddMenuEntry(
			LOCTEXT("MoveStepDown", "Move Down"), FText::GetEmpty(), FSlateIcon(),
			FUIAction(
				FExecuteAction::CreateSP(this, &SForgeMindIrEditor::MoveStepTo, Item, Index + 1),
				FCanExecuteAction::CreateLambda([Index, LastIndex]() { return Index < LastIndex; })));
		MenuBuilder.AddMenuEntry(
			LOCTEXT("MoveStepBottom", "Move to Bottom"), FText::GetEmpty(), FSlateIcon(),
			FUIAction(
				FExecuteAction::CreateSP(this, &SForgeMindIrEditor::MoveStepTo, Item, LastIndex),
				FCanExecuteAction::CreateLambda([Index, LastIndex]() { return Index < LastIndex; })));
		MenuBuilder.EndSection();

		FSlateApplication::Get().PushMenu(
			AsShared(),
			FWidgetPath(),
			MenuBuilder.MakeWidget(),
			FSlateApplication::Get().GetCursorPos(),
			FPopupTransitionEffect(FPopupTransitionEffect::ContextMenu));
	}

	/** Moves one step to a 0-based position through ir_move_step. */
	void MoveStepTo(const TSharedPtr<FIrStepItem> Item, const int32 TargetIndex)
	{
		if (!Item.IsValid())
		{
			return;
		}
		FForgeMindBridgeClient* Client = FForgeMindBridgeClient::ActiveInstance();
		if (Client == nullptr)
		{
			StatusText = TEXT("Bridge client is not running");
			return;
		}

		TSharedPtr<FJsonObject> Payload = MakeShared<FJsonObject>();
		Payload->SetStringField(TEXT("path"), AssetPath);
		Payload->SetStringField(TEXT("domain"), Domain);
		Payload->SetStringField(TEXT("stepId"), Item->StepId);
		Payload->SetNumberField(TEXT("toIndex"), TargetIndex);

		const TSharedPtr<FJsonObject> Response = Client->HandleIrMoveStep(Payload);
		bool bMoved = false;
		if (Response.IsValid())
		{
			Response->TryGetBoolField(TEXT("moved"), bMoved);
		}

		Refresh();
		if (bMoved)
		{
			StatusText = FString::Printf(TEXT("Moved %s to position %d"), *Item->StepId, TargetIndex + 1);
			return;
		}
		FString Reason;
		if (Response.IsValid())
		{
			Response->TryGetStringField(TEXT("reason"), Reason);
		}
		StatusText = Reason.IsEmpty() ? FString::Printf(TEXT("Rejected moving %s"), *Item->StepId) : Reason;
	}

	void OnStepSelected(TSharedPtr<FIrStepItem> Item, ESelectInfo::Type /*SelectInfo*/)
	{
		if (bUpdatingList)
		{
			// Programmatic re-selection: the caller owns the parameter editors,
			// so a widget is never destroyed from inside its own callback.
			return;
		}
		SelectedStep = Item;
		ShowParamsFor();
	}

	/** Re-reads the pipeline and the preview from the editor state. */
	void Refresh()
	{
		FString Error;
		const TArray<TSharedPtr<FIrStepItem>> Reloaded = ReadSteps(AssetPath, Domain, Error);

		bUpdatingList = true;
		Steps = Reloaded;
		if (StepListView.IsValid())
		{
			StepListView->RequestListRefresh();
		}
		if (Error.IsEmpty())
		{
			SelectedStep = Steps.Num() > 0 ? Steps[0] : nullptr;
			if (StepListView.IsValid() && SelectedStep.IsValid())
			{
				StepListView->SetSelection(SelectedStep);
			}
		}
		else
		{
			SelectedStep.Reset();
		}
		bUpdatingList = false;

		StatusText = Error.IsEmpty() ? FString::Printf(TEXT("%d step(s)"), Steps.Num()) : Error;
		ShowParamsFor();
		RefreshPreview();
	}

	/** Binds the details view to the selected step's schema object. */
	void ShowParamsFor()
	{
		if (!ParamsView.IsValid())
		{
			return;
		}
		// A different step has different applied values: start the live loop
		// with an empty write-back history.
		RefusedKey.Reset();
		RefusedValueText.Reset();
		LastLiveKey.Reset();
		LastLiveValue.Reset();
		bUnsavedLive = false;
		if (ParamsObject != nullptr)
		{
			ParamsObject->RemoveFromRoot();
			ParamsObject = nullptr;
		}

		if (!SelectedStep.IsValid() || !SelectedStep->Fields.IsValid())
		{
			ParamsView->SetObject(nullptr, true);
			return;
		}

		UObject* Params = ForgeMindIrStepParams::CreateForOp(SelectedStep->Op);
		if (Params == nullptr)
		{
			// Commands outside the pipeline (maps) carry no editor schema.
			ParamsView->SetObject(nullptr, true);
			return;
		}
		// The details view holds weak references only; root the schema object
		// until the next selection replaces it.
		Params->AddToRoot();
		ParamsObject = Params;

		ForgeMindIrStepParams::FillFromJson(Params, SelectedStep->Fields);
		ParamsView->SetObject(Params, true);
	}

	/**
	 * Live edit loop: the schema object is compared against the applied
	 * snapshot step and any parameter that moved is written back, so the
	 * preview follows a spin or colour drag. Writes are throttled because each
	 * one re-runs the whole pipeline and saves the package - at frame rate the
	 * editor would spend all its time inside the executor and stop accepting
	 * input.
	 */
	virtual void Tick(const FGeometry& AllottedGeometry, const double InCurrentTime, const float InDeltaTime) override
	{
		if (PreviewRefreshesLeft > 0)
		{
			--PreviewRefreshesLeft;
			RefreshPreview();
		}

		if (InCurrentTime - LastApplyTime >= LiveApplyInterval)
		{
			LastApplyTime = InCurrentTime;
			ApplyEditedParams(/*bSave=*/false);
		}
	}

	/**
	 * Writes back every parameter whose value differs from the snapshot. The
	 * drag path passes bSave=false (memory + snapshot only) so that moving a
	 * spin box does not rewrite the .uasset on every step.
	 */
	void ApplyEditedParams(const bool bSave)
	{
		if (bApplyingParams || bUpdatingList || ParamsObject == nullptr || !SelectedStep.IsValid())
		{
			return;
		}
		if (!SelectedStep->Fields.IsValid())
		{
			return;
		}

		const TSharedPtr<FJsonObject> Edited = ForgeMindIrStepParams::ToJson(ParamsObject);
		if (!Edited.IsValid())
		{
			return;
		}

		bApplyingParams = true;
		for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Edited->Values)
		{
			const TSharedPtr<FJsonValue> Applied = SelectedStep->Fields->TryGetField(Pair.Key);
			if (!Applied.IsValid() || JsonValuesEqual(Applied, Pair.Value))
			{
				// Keys outside the schema are never written back.
				continue;
			}
			const FString ValueText = JsonToText(Pair.Value);
			if (Pair.Key == RefusedKey && ValueText == RefusedValueText)
			{
				// Same refused value as last time: do not retry it, or the panel
				// would rebuild (and lose the edit) on every tick.
				continue;
			}
			if (!CommitParam(Pair.Key, Pair.Value, bSave))
			{
				RefusedKey = Pair.Key;
				RefusedValueText = ValueText;
				break;
			}
			if (!bSave)
			{
				// Remember what the last memory-only write was, so the finish
				// delegate can persist it with a single package save.
				LastLiveKey = Pair.Key;
				LastLiveValue = Pair.Value;
				bUnsavedLive = true;
			}
			if (Pair.Key == RefusedKey)
			{
				RefusedKey.Reset();
				RefusedValueText.Reset();
			}
		}
		bApplyingParams = false;
	}

	/** Persists the last memory-only write once the widget reports "finished". */
	void FlushLiveSave()
	{
		if (!bUnsavedLive || LastLiveKey.IsEmpty() || !LastLiveValue.IsValid() || !SelectedStep.IsValid())
		{
			return;
		}
		bUnsavedLive = false;
		CommitParam(LastLiveKey, LastLiveValue, /*bSave=*/true);
	}


	/**
	 * Writes one parameter through ir_set_step_param; the whole pipeline
	 * re-runs. Returns false when the executor refused the value.
	 */
	bool CommitParam(const FString& Key, const TSharedPtr<FJsonValue>& Value, const bool bSave)
	{
		if (!SelectedStep.IsValid() || !SelectedStep->Fields.IsValid() || !Value.IsValid())
		{
			return false;
		}
		FForgeMindBridgeClient* Client = FForgeMindBridgeClient::ActiveInstance();
		if (Client == nullptr)
		{
			StatusText = TEXT("Bridge client is not running");
			return false;
		}

		TSharedPtr<FJsonObject> Payload = MakeShared<FJsonObject>();
		Payload->SetStringField(TEXT("path"), AssetPath);
		Payload->SetStringField(TEXT("domain"), Domain);
		Payload->SetStringField(TEXT("stepId"), SelectedStep->StepId);
		Payload->SetStringField(TEXT("param"), Key);
		Payload->SetField(TEXT("value"), Value);
		Payload->SetBoolField(TEXT("save"), bSave);

		const TSharedPtr<FJsonObject> Response = Client->HandleIrSetStepParam(Payload);
		const bool bSet = Response.IsValid()
			&& (!Response->HasField(TEXT("set")) || Response->GetBoolField(TEXT("set")));
		if (!bSet)
		{
			FString Reason;
			if (Response.IsValid())
			{
				Response->TryGetStringField(TEXT("reason"), Reason);
			}
			StatusText = Reason.IsEmpty()
				? FString::Printf(TEXT("Rejected: %s"), *Key)
				: FString::Printf(TEXT("%s (Refresh re-reads the applied values)"), *Reason);
			return false;
		}

		// The write landed in the snapshot, so the diff baseline must carry the
		// same value: without this the next tick would see a difference again
		// and re-apply the parameter every frame.
		SelectedStep->Fields->SetField(Key, Value);
		if (Key == TEXT("name"))
		{
			SelectedStep->Name = Value->Type == EJson::String ? Value->AsString() : FString();
			if (StepListView.IsValid())
			{
				StepListView->RequestListRefresh();
			}
		}
		StatusText = FString::Printf(TEXT("Set %s = %s"), *Key, *JsonToText(Value));
		PreviewRefreshesLeft = 2;
		if (bSave && Key == LastLiveKey)
		{
			// Saved edition of the last live write: nothing is left unsaved.
			bUnsavedLive = false;
		}
		return true;
	}

	/** Mid-panel preview: the materialised asset for the active domain. */
	void RefreshPreview()
	{
		if (!PreviewBox.IsValid())
		{
			return;
		}

		if (Domain == TEXT("modeling"))
		{
			UStaticMesh* Mesh = LoadObject<UStaticMesh>(nullptr, *AssetPath);
			if (Mesh == nullptr)
			{
				PreviewBox->SetContent(
					SNew(STextBlock).Text(LOCTEXT("NoStaticMesh", "No static mesh for this asset")));
				return;
			}
			if (!MeshViewport.IsValid())
			{
				SAssignNew(MeshViewport, FForgeMindMeshPreviewViewport);
			}
			MeshViewport->SetMesh(AssetPath);
			PreviewBox->SetContent(MeshViewport.ToSharedRef());
			return;
		}

		UTexture2D* Texture = LoadObject<UTexture2D>(nullptr, *AssetPath);
		if (Texture == nullptr)
		{
			PreviewBox->SetContent(
				SNew(STextBlock).Text(LOCTEXT("NoTexture", "No decode-able texture for this asset")));
			return;
		}

		const int32 Width = Texture->GetSizeX();
		const int32 Height = Texture->GetSizeY();

		// A fresh brush per refresh: re-apply replaces the render resource, so a
		// cached brush may still reference the previous one.
		TSharedPtr<FSlateBrush> Brush = MakeShared<FSlateBrush>();
		Brush->SetResourceObject(Texture);
		Brush->ImageSize = FVector2D(Width, Height);
		Brush->DrawAs = ESlateBrushDrawType::Image;
		PreviewBrush = Brush;

		PreviewBox->SetContent(
			SNew(SBorder)
			.HAlign(HAlign_Center)
			.VAlign(VAlign_Center)
			[
				SNew(SBox)
				.WidthOverride(static_cast<float>(Width))
				.HeightOverride(static_cast<float>(Height))
				[
					SNew(SImage).Image(PreviewBrush.Get())
				]
			]);
	}

	FString Domain;
	FString AssetPath;
	FString Snapshot;

	TArray<TSharedPtr<FIrStepItem>> Steps;
	TSharedPtr<FIrStepItem> SelectedStep;

	TSharedPtr<SListView<TSharedPtr<FIrStepItem>>> StepListView;
	/** Engine details view bound to the selected step's schema object. */
	TSharedPtr<IDetailsView> ParamsView;
	/** Rooted transient schema object (ForgeMindIrStepParams). */
	UObject* ParamsObject = nullptr;
	TSharedPtr<SBox> PreviewBox;
	TSharedPtr<FSlateBrush> PreviewBrush;
	TSharedPtr<FForgeMindMeshPreviewViewport> MeshViewport;

	/** True while the list is refreshed programmatically (no details rebind). */
	bool bUpdatingList = false;

	/** Re-entrancy guard for the per-tick parameter write-back. */
	bool bApplyingParams = false;

	/** Seconds between live write-backs (each one re-runs the whole pipeline). */
	static constexpr double LiveApplyInterval = 0.1;

	double LastApplyTime = 0.0;

	/** Last refused (key, value): retrying it every tick would lock the panel. */
	FString RefusedKey;
	FString RefusedValueText;

	/** Last memory-only write, flushed with a package save on edit finish. */
	FString LastLiveKey;
	TSharedPtr<FJsonValue> LastLiveValue;
	bool bUnsavedLive = false;

	/**
	 * Extra preview rebuilds after a live edit: the executor replaces the
	 * texture's render resource, and Slate may still hold the previous one for
	 * the frame in which the edit was applied.
	 */
	int32 PreviewRefreshesLeft = 0;

	FString StatusText;
};

namespace
{
	/** The single open panel (contract 7.8: one instance at a time). */
	TWeakPtr<SWindow> GIrEditorWindow;
}

void ShowForgeMindIrEditorWindow(const FString& Domain, const FString& AssetPath, const FString& Snapshot)
{
	if (TSharedPtr<SWindow> Existing = GIrEditorWindow.Pin())
	{
		Existing->RequestDestroyWindow();
		GIrEditorWindow.Reset();
	}

	TSharedRef<SWindow> Window = SNew(SWindow)
		.Title(FText::FromString(FString::Printf(TEXT("ForgeMind %s Instruction Editor"), DomainTitle(Domain))))
		.ClientSize(FVector2D(1180.f, 720.f))
		.SupportsMinimize(true)
		.SupportsMaximize(true)
		[
			SNew(SBorder)
			.Padding(4.f)
			[
				SNew(SForgeMindIrEditor)
				.Domain(Domain)
				.AssetPath(AssetPath)
				.Snapshot(Snapshot)
			]
		];

	GIrEditorWindow = Window;
	FSlateApplication::Get().AddWindow(Window);
}

#undef LOCTEXT_NAMESPACE
