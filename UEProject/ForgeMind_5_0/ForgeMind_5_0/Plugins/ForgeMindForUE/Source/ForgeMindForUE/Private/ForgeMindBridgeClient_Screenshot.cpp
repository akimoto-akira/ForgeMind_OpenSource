// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// Editor screenshot capture. Three handlers:
//
// list_windows  - enumerate all top-level Slate windows (title, size, position)
// take_screenshot - capture the editor screen via FScreenshotRequest,
//   optionally specifying a save path and whether to include UI. An empty
//   save path is refused: a silent default would write the capture somewhere
//   the caller did not name and still report success.
// high_res_shot - high-resolution capture via the editor's HighResShot config
//   (resolution + filename). An empty filename is refused the same way.
//
// FScreenshotRequest::RequestScreenshot is asynchronous: it sets a flag
// that the viewport reads on the next frame. We register a delegate on
// OnScreenshotRequestProcessed and block with a ticker-based wait until
// the screenshot is written or a timeout expires.

#include "ForgeMindBridgeClient.h"

#include "Dom/JsonValue.h"
#include "Framework/Application/SlateApplication.h"
#include "Interfaces/IMainFrameModule.h"
#include "Widgets/SWindow.h"
#include "UnrealClient.h"
#include "HighResScreenshot.h"
#include "ImageUtils.h"
#include "IR/ForgeMindIRHandler.h"
#include "Engine/Texture2D.h"
#include "Engine/StaticMesh.h"
#include "Engine/TextureRenderTarget2D.h"
#include "Engine/StaticMeshActor.h"
#include "Engine/SceneCapture2D.h"
#include "Components/StaticMeshComponent.h"
#include "Components/SceneCaptureComponent2D.h"
#include "TextureResource.h"
#include "Misc/FileHelper.h"
#include "Misc/ScopeExit.h"
#include "Misc/Paths.h"
#include "HAL/FileManager.h"

// ---------------------------------------------------------------------------
// list_windows - enumerate all top-level Slate windows
// ---------------------------------------------------------------------------

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleListWindows(const TSharedPtr<FJsonObject>& Payload)
{
	TArray<TSharedRef<SWindow>> TopLevelWindows = FSlateApplication::Get().GetTopLevelWindows();

	TArray<TSharedPtr<FJsonValue>> WindowsArray;
	for (int32 Index = 0; Index < TopLevelWindows.Num(); ++Index)
	{
		const TSharedRef<SWindow>& Window = TopLevelWindows[Index];

		TSharedRef<FJsonObject> WindowObj = MakeShared<FJsonObject>();
		WindowObj->SetNumberField(TEXT("index"), Index);

		FText Title = Window->GetTitle();
		WindowObj->SetStringField(TEXT("title"), Title.ToString());

		// GetSizeInScreen returns the full window size including title bar
		const FVector2D Size = Window->GetSizeInScreen();
		WindowObj->SetNumberField(TEXT("width"), static_cast<double>(Size.X));
		WindowObj->SetNumberField(TEXT("height"), static_cast<double>(Size.Y));

		// Window position on screen
		const FGeometry Geometry = Window->GetWindowGeometryInScreen();
		const FVector2D Position = Geometry.GetAbsolutePosition();
		WindowObj->SetNumberField(TEXT("x"), static_cast<double>(Position.X));
		WindowObj->SetNumberField(TEXT("y"), static_cast<double>(Position.Y));

		// Type name for identification (e.g. "SWindow", "SDockTab" etc.)
		WindowObj->SetStringField(TEXT("type"), Window->GetTypeAsString());

		// Is this the active window?
		TSharedPtr<SWindow> ActiveWindow = FSlateApplication::Get().GetActiveTopLevelWindow();
		WindowObj->SetBoolField(TEXT("isActive"), ActiveWindow == Window);

		WindowsArray.Add(MakeShared<FJsonValueObject>(WindowObj));
	}

	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	Result->SetArrayField(TEXT("windows"), WindowsArray);
	Result->SetNumberField(TEXT("count"), static_cast<double>(WindowsArray.Num()));

	return Result;
}

// ---------------------------------------------------------------------------
// take_screenshot - capture the editor screen
// ---------------------------------------------------------------------------

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleTakeScreenshot(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	bool bEditorCapture = true;
	bool bShowUI = true;
	FString SavePath;
	bool bAddFilenameSuffix = false;

	if (Payload.IsValid())
	{
		Payload->TryGetBoolField(TEXT("editor"), bEditorCapture);
		Payload->TryGetBoolField(TEXT("show_ui"), bShowUI);
		Payload->TryGetStringField(TEXT("save_path"), SavePath);
		Payload->TryGetBoolField(TEXT("add_filename_suffix"), bAddFilenameSuffix);
	}

	if (SavePath.IsEmpty())
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: save_path - an empty path is refused, the capture must go where the caller names it"));
		return Result;
	}

	// Bare filenames (no directory part) land in the project's Saved/Screenshots
	// folder. Everything is then resolved to a forward-slash ABSOLUTE path: the
	// engine's screenshot writer only honors a caller path that contains '/',
	// otherwise CreateViewportScreenShotFilename prepends its own relative save
	// directory and the capture lands wherever the editor's working directory
	// points (run 20261206_0021: a ScreenShotDir() path full of "..\.." segments
	// was treated as a bare filename, the engine re-prepended its relative dir,
	// and both captures vanished without a trace).
	const FString BaseDir = FPaths::ConvertRelativePathToFull(FPaths::ProjectSavedDir() / TEXT("Screenshots"));
	if (!SavePath.Contains(TEXT("/")) && !SavePath.Contains(TEXT("\\")))
	{
		SavePath = BaseDir / SavePath;
	}
	else
	{
		SavePath = FPaths::ConvertRelativePathToFull(SavePath);
	}

	if (bEditorCapture)
	{
		// Whole-window capture: Slate redraws the main editor window and reads
		// back every panel synchronously. The FScreenshotRequest path only ever
		// sees a viewport backbuffer - the editor chrome (toolbars, content
		// browser, docked panels) exists only in the window layout.
		TSharedPtr<SWindow> MainWindow = FModuleManager::LoadModuleChecked<IMainFrameModule>(TEXT("MainFrame")).GetParentWindow();
		if (!MainWindow.IsValid())
		{
			Result->SetBoolField(TEXT("requested"), false);
			Result->SetStringField(TEXT("reason"), TEXT("The main editor window is not available for a window capture"));
			return Result;
		}

		TArray<FColor> Bitmap;
		FIntVector Size;
		if (!FSlateApplication::Get().TakeScreenshot(MainWindow.ToSharedRef(), Bitmap, Size))
		{
			Result->SetBoolField(TEXT("requested"), false);
			Result->SetStringField(TEXT("reason"), TEXT("Slate could not read back the editor window pixels"));
			return Result;
		}

		if (bAddFilenameSuffix)
		{
			// Same unique-suffix behavior FScreenshotRequest applies for the
			// viewport path, so re-runs do not overwrite previous captures.
			FString Candidate = SavePath;
			if (FPaths::GetExtension(Candidate).IsEmpty())
			{
				Candidate += TEXT(".png");
			}
			FString Generated;
			if (FFileHelper::GenerateNextBitmapFilename(FPaths::GetBaseFilename(Candidate, /*bRemovePath=*/false), TEXT("png"), Generated))
			{
				SavePath = Generated;
			}
		}
		else if (FPaths::GetExtension(SavePath).IsEmpty())
		{
			SavePath += TEXT(".png");
		}

		// PNG write, no row flip - same encoding the engine's own viewport
		// screenshot saver uses (GameViewportClient::ProcessScreenShots).
		TArray64<uint8> PngData;
		FImageUtils::PNGCompressImageArray(Size.X, Size.Y, Bitmap, PngData);
		if (!FFileHelper::SaveArrayToFile(PngData, *SavePath))
		{
			Result->SetBoolField(TEXT("requested"), false);
			Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Writing the PNG to '%s' failed"), *SavePath));
			return Result;
		}

		Result->SetBoolField(TEXT("requested"), true);
		Result->SetStringField(TEXT("path"), SavePath);
		Result->SetNumberField(TEXT("width"), static_cast<double>(Size.X));
		Result->SetNumberField(TEXT("height"), static_cast<double>(Size.Y));
		Result->SetStringField(TEXT("mode"), TEXT("editor_window"));
		return Result;
	}

	// Viewport-only capture through the async FScreenshotRequest pipeline.
	// Ensure the directory exists
	const FString Dir = FPaths::GetPath(SavePath);
	if (!Dir.IsEmpty() && !IFileManager::Get().DirectoryExists(*Dir))
	{
		IFileManager::Get().MakeDirectory(*Dir, true);
	}

	// Request the screenshot. FScreenshotRequest is asynchronous: it
	// sets bIsScreenshotRequested=true, and the viewport reads this
	// flag on the next frame, captures, writes the file, then fires
	// OnScreenshotRequestProcessed.
	FScreenshotRequest::RequestScreenshot(SavePath, bShowUI, bAddFilenameSuffix);

	Result->SetBoolField(TEXT("requested"), true);
	Result->SetStringField(TEXT("path"), SavePath);
	Result->SetBoolField(TEXT("show_ui"), bShowUI);
	Result->SetStringField(TEXT("mode"), TEXT("viewport"));
	Result->SetStringField(TEXT("note"),
		TEXT("Screenshot is captured asynchronously on the next frame. ")
		TEXT("The file appears shortly at the returned path. ")
		TEXT("Subscribe to FScreenshotRequest::OnScreenshotRequestProcessed for completion notification."));

	return Result;
}

// ---------------------------------------------------------------------------
// high_res_shot - high-resolution viewport capture
//
// Drives the editor's own HighResShot path: the FHighResScreenshotConfig
// parses a "WxH" resolution exactly like the HighResShot console command,
// then the active viewport performs the capture. The filename is set through
// the config (SetFilename) rather than a filename= console argument so the
// empty check happens before any engine parsing. Bare filenames resolve to
// the engine's screenshot dir, same rule as take_screenshot.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleHighResShot(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	double ResXValue = 0;
	double ResYValue = 0;
	FString Filename;
	if (Payload.IsValid())
	{
		Payload->TryGetNumberField(TEXT("resX"), ResXValue);
		Payload->TryGetNumberField(TEXT("resY"), ResYValue);
		Payload->TryGetStringField(TEXT("filename"), Filename);
	}
	const int32 ResX = static_cast<int32>(ResXValue);
	const int32 ResY = static_cast<int32>(ResYValue);

	if (ResX <= 0 || ResY <= 0)
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required fields: resX, resY (positive integers)"));
		return Result;
	}
	if (Filename.IsEmpty())
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: filename - an empty path is refused, the capture must go where the caller names it"));
		return Result;
	}

	// Bare filenames (no directory part) land in the project's Saved/Screenshots
	// folder; the same forward-slash absolute resolution as take_screenshot
	// applies - the engine re-prepends its own relative directory to any path
	// without a '/' and the capture disappears relative to the editor's CWD.
	const FString BaseDir = FPaths::ConvertRelativePathToFull(FPaths::ProjectSavedDir() / TEXT("Screenshots"));
	if (!Filename.Contains(TEXT("/")) && !Filename.Contains(TEXT("\\")))
	{
		Filename = BaseDir / Filename;
	}
	else
	{
		Filename = FPaths::ConvertRelativePathToFull(Filename);
	}
	const FString Dir = FPaths::GetPath(Filename);
	if (!Dir.IsEmpty() && !IFileManager::Get().DirectoryExists(*Dir))
	{
		IFileManager::Get().MakeDirectory(*Dir, true);
	}

	FViewport* Viewport = GEditor != nullptr ? GEditor->GetActiveViewport() : nullptr;
	if (Viewport == nullptr)
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No active editor viewport to capture"));
		return Result;
	}

	FHighResScreenshotConfig& Config = GetHighResScreenshotConfig();
	Config.SetFilename(Filename);
	const FString Cmd = FString::Printf(TEXT("%dx%d"), ResX, ResY);
	if (!Config.ParseConsoleCommand(Cmd, *GLog))
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("The HighResShot config rejected the resolution %dx%d"), ResX, ResY));
		return Result;
	}
	if (!Viewport->TakeHighResScreenShot())
	{
		Result->SetBoolField(TEXT("requested"), false);
		Result->SetStringField(TEXT("reason"), TEXT("The viewport refused the high-res capture"));
		return Result;
	}

	Result->SetBoolField(TEXT("requested"), true);
	Result->SetNumberField(TEXT("resX"), static_cast<double>(ResX));
	Result->SetNumberField(TEXT("resY"), static_cast<double>(ResY));
	Result->SetStringField(TEXT("path"), Filename);
	Result->SetStringField(TEXT("note"),
		TEXT("High-res capture is processed asynchronously on the next frames. ")
		TEXT("The file appears shortly at the returned path."));
	return Result;
}

// Export an existing UTexture2D to a caller-specified PNG path. Diagnostic /
// tool capability only: reads mip0 pixels, never touches IR or snapshots.
// The caller chooses the exact path - no silent default directory or filename.
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleExportTexturePng(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	FString AssetPath;
	FString SavePath;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("path"), AssetPath) || AssetPath.IsEmpty())
	{
		Result->SetBoolField(TEXT("success"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Missing required field: path"));
		Result->SetStringField(TEXT("errorCode"), TEXT("E010"));
		return Result;
	}
	if (!Payload->TryGetStringField(TEXT("save_path"), SavePath) || SavePath.IsEmpty())
	{
		Result->SetBoolField(TEXT("success"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Missing required field: save_path"));
		Result->SetStringField(TEXT("errorCode"), TEXT("E010"));
		return Result;
	}
	// save_path must name a file, not an existing directory. Missing parent
	// directories are fine (SaveArrayToFile creates them) - that is useful for
	// callers handing the PNG to an image-recognition model.
	if (IFileManager::Get().DirectoryExists(*SavePath))
	{
		Result->SetBoolField(TEXT("success"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("save_path '%s' is a directory, not a file path"), *SavePath));
		Result->SetStringField(TEXT("errorCode"), TEXT("E010"));
		return Result;
	}

	UTexture2D* Texture = Cast<UTexture2D>(ForgeMindIR::ResolveObjectPath(AssetPath, UTexture2D::StaticClass()));
	if (Texture == nullptr)
	{
		Result->SetBoolField(TEXT("success"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Asset '%s' is not a readable UTexture2D"), *AssetPath));
		Result->SetStringField(TEXT("errorCode"), TEXT("E010"));
		return Result;
	}

	const int32 W = Texture->Source.GetSizeX();
	const int32 H = Texture->Source.GetSizeY();
	if (W <= 0 || H <= 0)
	{
		Result->SetBoolField(TEXT("success"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Texture '%s' has no mip0 source pixels"), *AssetPath));
		Result->SetStringField(TEXT("errorCode"), TEXT("E015"));
		return Result;
	}
	TArray64<uint8> MipData;
	if (!Texture->Source.GetMipData(MipData, 0))
	{
		Result->SetBoolField(TEXT("success"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Texture '%s' mip0 read failed"), *AssetPath));
		Result->SetStringField(TEXT("errorCode"), TEXT("E015"));
		return Result;
	}

	// Normalize mip0 bytes into FColor (BGRA8 is the editor-source common case).
	const ETextureSourceFormat Format = Texture->Source.GetFormat();
	const int32 Count = W * H;
	const int32 Bpp = FTextureSource::GetBytesPerPixel(Format);
	TArray<FColor> Pixels;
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
			else
			{
				Result->SetBoolField(TEXT("success"), false);
				Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Unsupported texture source format for export: %d"), (int32)Format));
				Result->SetStringField(TEXT("errorCode"), TEXT("E010"));
				return Result;
			}
		}
	}
	else
	{
		Result->SetBoolField(TEXT("success"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Mip0 byte count does not match texture dimensions"));
		Result->SetStringField(TEXT("errorCode"), TEXT("E015"));
		return Result;
	}

	TArray64<uint8> PngData;
	FImageUtils::PNGCompressImageArray(W, H, Pixels, PngData);
	if (!FFileHelper::SaveArrayToFile(PngData, *SavePath))
	{
		Result->SetBoolField(TEXT("success"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Writing the PNG to '%s' failed"), *SavePath));
		Result->SetStringField(TEXT("errorCode"), TEXT("E010"));
		return Result;
	}

	Result->SetBoolField(TEXT("success"), true);
	Result->SetStringField(TEXT("path"), AssetPath);
	Result->SetStringField(TEXT("save_path"), SavePath);
	Result->SetNumberField(TEXT("width"), W);
	Result->SetNumberField(TEXT("height"), H);
	return Result;
}

// ---------------------------------------------------------------------------
// inspect_model_view - offscreen render of a static mesh from any camera pose
//
// Renders the mesh in the editor world via a transient StaticMeshActor and a
// ShowOnlyList SceneCapture2D into a render target, then writes the read-back
// PNG to the caller's save_path. Independent of editor windows and tabs; the
// current level's geometry is excluded and temporary actors are destroyed.
// Camera pose: explicit location [x,y,z] + optional rotation [pitch,yaw,roll],
// or orbit {yaw, pitch, distance} around the mesh bounds center (default).
// A read-only operation: no IR, no asset geometry, no snapshot baseline.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleInspectModelView(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();
	auto Fail = [&Result](const FString& Reason, const TCHAR* Code) -> TSharedPtr<FJsonObject>
	{
		Result->SetBoolField(TEXT("success"), false);
		Result->SetStringField(TEXT("reason"), Reason);
		Result->SetStringField(TEXT("errorCode"), Code);
		return Result;
	};

	FString AssetPath;
	FString SavePath;
	if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("path"), AssetPath) || AssetPath.IsEmpty())
		return Fail(TEXT("Missing required field: path"), TEXT("E010"));
	if (!Payload->TryGetStringField(TEXT("save_path"), SavePath))
	{
		// EditorCall serializes anonymous payloads in camelCase, so save_path
		// arrives as savePath from the MCP test harness.
		Payload->TryGetStringField(TEXT("savePath"), SavePath);
	}
	if (SavePath.IsEmpty())
		return Fail(TEXT("Missing required field: save_path - the caller chooses where the image goes"), TEXT("E010"));
	if (IFileManager::Get().DirectoryExists(*SavePath))
		return Fail(FString::Printf(TEXT("save_path '%s' is a directory, not a file path"), *SavePath), TEXT("E010"));

	UStaticMesh* Mesh = Cast<UStaticMesh>(ForgeMindIR::ResolveObjectPath(AssetPath, UStaticMesh::StaticClass()));
	if (Mesh == nullptr)
		return Fail(FString::Printf(TEXT("Static mesh '%s' not found"), *AssetPath), TEXT("E010"));

	const FBoxSphereBounds Bounds = Mesh->GetBounds();
	const FVector Center = Bounds.Origin;
	const double Radius = FMath::Max(Bounds.SphereRadius, 1.0);

	const TArray<TSharedPtr<FJsonValue>>* LocArr = nullptr;
	FVector CamLocation = Center - FRotator(-20.0, -45.0, 0.0).Vector() * (Radius * 3.0);
	FRotator CamRotation = (Center - CamLocation).Rotation();
	if (Payload->TryGetArrayField(TEXT("location"), LocArr) && LocArr != nullptr && LocArr->Num() >= 3)
	{
		CamLocation = FVector((*LocArr)[0]->AsNumber(), (*LocArr)[1]->AsNumber(), (*LocArr)[2]->AsNumber());
		const TArray<TSharedPtr<FJsonValue>>* RotArr = nullptr;
		if (Payload->TryGetArrayField(TEXT("rotation"), RotArr) && RotArr != nullptr && RotArr->Num() >= 3)
		{
			CamRotation = FRotator((*RotArr)[0]->AsNumber(), (*RotArr)[1]->AsNumber(), (*RotArr)[2]->AsNumber());
		}
		else
		{
			CamRotation = (Center - CamLocation).Rotation();
		}
	}
	else
	{
		const TSharedPtr<FJsonObject>* Orbit = nullptr;
		double Yaw = -45.0;
		double Pitch = -20.0;
		double Distance = Radius * 3.0;
		if (Payload->TryGetObjectField(TEXT("orbit"), Orbit) && Orbit != nullptr && Orbit->IsValid())
		{
			(*Orbit)->TryGetNumberField(TEXT("yaw"), Yaw);
			(*Orbit)->TryGetNumberField(TEXT("pitch"), Pitch);
			(*Orbit)->TryGetNumberField(TEXT("distance"), Distance);
		}
		CamRotation = FRotator(Pitch, Yaw, 0.0);
		CamLocation = Center - CamRotation.Vector() * Distance;
	}

	double WidthValue = 1024.0;
	double HeightValue = 768.0;
	double Fov = 50.0;
	Payload->TryGetNumberField(TEXT("width"), WidthValue);
	Payload->TryGetNumberField(TEXT("height"), HeightValue);
	Payload->TryGetNumberField(TEXT("fov"), Fov);
	const int32 Width = FMath::Clamp(static_cast<int32>(WidthValue), 64, 4096);
	const int32 Height = FMath::Clamp(static_cast<int32>(HeightValue), 64, 4096);
	Fov = FMath::Clamp(Fov, 10.0, 120.0);

	UTextureRenderTarget2D* RenderTarget = NewObject<UTextureRenderTarget2D>();
	RenderTarget->RenderTargetFormat = RTF_RGBA8;
	RenderTarget->ClearColor = FLinearColor(0.10f, 0.10f, 0.11f, 1.0f);
	RenderTarget->InitAutoFormat(Width, Height);
	RenderTarget->UpdateResourceImmediate(true);

	// Render inside the real editor world (full lighting, exposure and post
	// processing), using a transient mesh actor and a ShowOnlyList capture so
	// neither the current level geometry nor the temporary actors persist.
	UWorld* World = GEditor != nullptr ? GEditor->GetEditorWorldContext().World() : nullptr;
	if (World == nullptr)
		return Fail(TEXT("No editor world available for offscreen capture"), TEXT("E016"));
	UPackage* WorldPackage = World->GetOutermost();
	const bool bWasDirty = WorldPackage != nullptr ? WorldPackage->IsDirty() : false;
	AStaticMeshActor* TempActor = nullptr;
	ASceneCapture2D* CaptureActor = nullptr;
	ON_SCOPE_EXIT
	{
		if (CaptureActor != nullptr) World->DestroyActor(CaptureActor);
		if (TempActor != nullptr) World->DestroyActor(TempActor);
		if (WorldPackage != nullptr) WorldPackage->SetDirtyFlag(bWasDirty);
	};

	FActorSpawnParameters SpawnParams;
	SpawnParams.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	SpawnParams.ObjectFlags = RF_Transient;
	TempActor = World->SpawnActor<AStaticMeshActor>(FVector::ZeroVector, FRotator::ZeroRotator, SpawnParams);
	if (TempActor == nullptr)
		return Fail(TEXT("Could not spawn the transient preview mesh actor"), TEXT("E016"));
	UStaticMeshComponent* TempMeshComp = TempActor->GetStaticMeshComponent();
	TempMeshComp->SetMobility(EComponentMobility::Movable);
	TempMeshComp->SetStaticMesh(Mesh);
	TempMeshComp->SetVisibility(true);
	TempMeshComp->SetHiddenInGame(false);
	TempActor->SetIsTemporarilyHiddenInEditor(false);

	CaptureActor = World->SpawnActor<ASceneCapture2D>(CamLocation, CamRotation, SpawnParams);
	if (CaptureActor == nullptr)
		return Fail(TEXT("Could not spawn the transient scene capture actor"), TEXT("E016"));
	USceneCaptureComponent2D* Capture = CaptureActor->GetCaptureComponent2D();
	Capture->TextureTarget = RenderTarget;
	Capture->CaptureSource = SCS_FinalColorLDR;
	Capture->FOVAngle = static_cast<float>(Fov);
	Capture->bCaptureEveryFrame = false;
	Capture->bCaptureOnMovement = false;
	Capture->ShowFlags.SetLighting(true);
	Capture->ShowFlags.SetMaterials(true);
	Capture->ShowFlags.SetPostProcessing(true);
	// Neutral studio background: suppress the editor level's sky/atmosphere
	// and fog instead of capturing a dark blue horizon band.
	Capture->ShowFlags.SetAtmosphere(false);
	Capture->ShowFlags.SetFog(false);
	Capture->ShowFlags.SetVolumetricFog(false);
	Capture->ShowOnlyActorComponents(TempActor, /*bIncludeFromChildActors=*/false);
	Capture->bAlwaysPersistRenderingState = true;
	Capture->PostProcessBlendWeight = 1.0f;
	// Deterministic exposure: manual metering with iterative correction. A
	// fresh capture has no eye-adaptation history (and CaptureScene deltas
	// are ~0 so adaptation never converges), and the hosting map's lighting
	// rig varies, so a fixed bias renders daylight maps near-black. Measure
	// the frame mean and shift the manual bias in log2 steps toward the
	// preview target, both directions, until inside the band (max 3 fixes).
	Capture->PostProcessSettings.bOverride_AutoExposureMethod = true;
	Capture->PostProcessSettings.AutoExposureMethod = AEM_Manual;
	Capture->PostProcessSettings.bOverride_AutoExposureBias = true;
	Capture->PostProcessSettings.AutoExposureBias = 12.0f; // near daylight EV100
	Capture->MarkRenderStateDirty();

	auto MeasureFrameMean = [&RenderTarget]() -> double
	{
		FTextureRenderTargetResource* Res = RenderTarget->GameThread_GetRenderTargetResource();
		if (Res == nullptr)
		{
			return 0.0;
		}
		TArray<FColor> Pixels;
		if (!Res->ReadPixels(Pixels, FReadSurfaceDataFlags(RCM_UNorm)))
		{
			return 0.0;
		}
		double Sum = 0.0;
		for (const FColor& Pixel : Pixels)
		{
			Sum += (0.2126 * Pixel.R + 0.7152 * Pixel.G + 0.0722 * Pixel.B) / 255.0;
		}
		return Pixels.Num() > 0 ? Sum / Pixels.Num() : 0.0;
	};

	for (int32 Pass = 0; Pass < 3; ++Pass)
	{
		for (int32 Frame = 0; Frame < 2; ++Frame)
		{
			Capture->CaptureScene();
			FlushRenderingCommands();
		}
		const double Mean = MeasureFrameMean();
		// With a black background the mean is dominated by the model covering
		// ~15% of the frame, so target ~0.09 frame mean (model mid-grey with
		// visible shading, not blown-out white).
		if (Mean >= 0.05 && Mean <= 0.14)
		{
			break; // inside the preview band
		}
		double NextBias = static_cast<double>(Capture->PostProcessSettings.AutoExposureBias);
		NextBias += Mean > 0.001 ? FMath::Log2(0.09 / Mean) : 6.0; // effectively black: step up hard
		Capture->PostProcessSettings.AutoExposureBias = static_cast<float>(FMath::Clamp(NextBias, -8.0, 16.0));
	}

	FTextureRenderTargetResource* RTResource = RenderTarget->GameThread_GetRenderTargetResource();
	TArray<FColor> Bitmap;
	if (RTResource == nullptr || !RTResource->ReadPixels(Bitmap, FReadSurfaceDataFlags(RCM_UNorm)))
		return Fail(TEXT("Could not read back the offscreen preview capture"), TEXT("E016"));

	int32 NonBlackPixels = 0;
	for (const FColor& Pixel : Bitmap)
	{
		if (Pixel.R > 8 || Pixel.G > 8 || Pixel.B > 8)
		{
			++NonBlackPixels;
		}
	}
	if (NonBlackPixels == 0)
		return Fail(TEXT("Offscreen preview capture produced an all-black image"), TEXT("E016"));

	SavePath = FPaths::ConvertRelativePathToFull(SavePath);
	if (FPaths::GetExtension(SavePath).IsEmpty())
	{
		SavePath += TEXT(".png");
	}
	const FString Dir = FPaths::GetPath(SavePath);
	if (!Dir.IsEmpty() && !IFileManager::Get().DirectoryExists(*Dir))
	{
		IFileManager::Get().MakeDirectory(*Dir, true);
	}
	TArray64<uint8> PngData;
	FImageUtils::PNGCompressImageArray(Width, Height, Bitmap, PngData);
	if (!FFileHelper::SaveArrayToFile(PngData, *SavePath))
		return Fail(FString::Printf(TEXT("Writing the PNG to '%s' failed"), *SavePath), TEXT("E010"));

	Result->SetBoolField(TEXT("success"), true);
	Result->SetStringField(TEXT("path"), SavePath);
	Result->SetNumberField(TEXT("width"), static_cast<double>(Width));
	Result->SetNumberField(TEXT("height"), static_cast<double>(Height));
	Result->SetStringField(TEXT("mode"), TEXT("preview_capture"));
	Result->SetNumberField(TEXT("boundsRadius"), Radius);
	Result->SetNumberField(TEXT("nonBlackPixels"), static_cast<double>(NonBlackPixels));
	Result->SetNumberField(TEXT("showOnlyCount"), static_cast<double>(Capture->ShowOnlyComponents.Num()));
	Result->SetArrayField(TEXT("boundsOrigin"), {
		MakeShared<FJsonValueNumber>(Bounds.Origin.X),
		MakeShared<FJsonValueNumber>(Bounds.Origin.Y),
		MakeShared<FJsonValueNumber>(Bounds.Origin.Z)
	});
	Result->SetArrayField(TEXT("boundsExtent"), {
		MakeShared<FJsonValueNumber>(Bounds.BoxExtent.X),
		MakeShared<FJsonValueNumber>(Bounds.BoxExtent.Y),
		MakeShared<FJsonValueNumber>(Bounds.BoxExtent.Z)
	});
	Result->SetArrayField(TEXT("cameraLocation"), {
		MakeShared<FJsonValueNumber>(CamLocation.X),
		MakeShared<FJsonValueNumber>(CamLocation.Y),
		MakeShared<FJsonValueNumber>(CamLocation.Z)
	});
	Result->SetArrayField(TEXT("cameraRotation"), {
		MakeShared<FJsonValueNumber>(CamRotation.Pitch),
		MakeShared<FJsonValueNumber>(CamRotation.Yaw),
		MakeShared<FJsonValueNumber>(CamRotation.Roll)
	});
	return Result;
}