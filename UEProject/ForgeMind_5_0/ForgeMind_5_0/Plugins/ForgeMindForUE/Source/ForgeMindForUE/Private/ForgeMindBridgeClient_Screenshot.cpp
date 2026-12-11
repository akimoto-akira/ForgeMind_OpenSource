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
#include "Misc/FileHelper.h"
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