// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// Automation driver commands (create / find / destroy), split out of
// ForgeMindBridgeClient.cpp. While the driver is enabled it globally reroutes
// Slate input - every command outside this file must assume the editor's
// normal input path is suspended until automation_driver_destroy runs.

#include "ForgeMindBridgeClient.h"

#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"
#include "IAutomationDriverModule.h"
#include "IAutomationDriver.h"
#include "IDriverElement.h"
#include "LocateBy.h"
#include "Misc/PackageName.h"

namespace
{
	// One driver per editor session, owned by this translation unit only.
	TSharedPtr<IAutomationDriver, ESPMode::ThreadSafe> GActiveDriver;
}

// ---------------------------------------------------------------------------
// automation_driver_create
//
// Enables the automation driver module and creates the driver. Creation is
// idempotent: a second create reports success with a note instead of stacking
// a second driver on top of the first.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleAutomationDriverCreate(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	IAutomationDriverModule& Module = FModuleManager::LoadModuleChecked<IAutomationDriverModule>(TEXT("AutomationDriver"));

	if (GActiveDriver.IsValid())
	{
		Result->SetBoolField(TEXT("created"), true);
		Result->SetStringField(TEXT("note"), TEXT("A driver is already active - reused"));
		return Result;
	}

	Module.Enable();
	GActiveDriver = Module.CreateDriver();
	if (!GActiveDriver.IsValid())
	{
		Module.Disable();
		Result->SetBoolField(TEXT("created"), false);
		Result->SetStringField(TEXT("reason"), TEXT("The automation driver module refused to create a driver"));
		return Result;
	}

	Result->SetBoolField(TEXT("created"), true);
	Result->SetStringField(TEXT("note"), TEXT("Slate input is now routed through the automation driver - call automation_driver_destroy to restore the normal input path"));
	return Result;
}

// ---------------------------------------------------------------------------
// automation_driver_find
//
// Locates one widget through the driver. The locator string is "type=value":
//   name=X  -> By::Path(X) - the engine's documented Tag/TagMetadata match
//             (LocateBy.h: a plain-text path segment matches a widget tagged
//             with that text); this is the engine's own identity-by-name
//             mechanism, not a bridge-invented search.
//   path=X  -> By::Path(X) - raw path pattern passthrough
//   id=X    -> By::Id(X)   - explicit driver Id metadata
// An unknown prefix is refused instead of guessed.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleAutomationDriverFind(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString Locator;
	if (!Payload.IsValid()
		|| !Payload->TryGetStringField(TEXT("locator"), Locator) || Locator.IsEmpty())
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: locator (e.g. name=BasicOps, path=#Suite//Piano, id=MyWidgetId)"));
		return Result;
	}
	if (!GActiveDriver.IsValid())
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No active automation driver - call automation_driver_create first"));
		return Result;
	}

	const int32 Separator = Locator.Find(TEXT("="));
	if (Separator == INDEX_NONE)
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Locator '%s' lacks a type prefix (expected name=, path= or id=)"), *Locator));
		return Result;
	}
	const FString Type = Locator.Left(Separator).TrimStartAndEnd().ToLower();
	const FString Value = Locator.Mid(Separator + 1).TrimStartAndEnd();
	if (Value.IsEmpty())
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Locator '%s' has an empty value after the prefix"), *Locator));
		return Result;
	}

	TSharedPtr<IElementLocator, ESPMode::ThreadSafe> ElementLocator;
	if (Type == TEXT("name") || Type == TEXT("path"))
	{
		ElementLocator = By::Path(Value);
	}
	else if (Type == TEXT("id"))
	{
		ElementLocator = By::Id(Value);
	}
	if (!ElementLocator.IsValid())
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Unknown locator type '%s' (supported: name=, path=, id=)"), *Type));
		return Result;
	}

	const TSharedRef<IDriverElement, ESPMode::ThreadSafe> Element = GActiveDriver->FindElement(ElementLocator.ToSharedRef());
	const bool bExists = Element->Exists();
	Result->SetBoolField(TEXT("found"), bExists);
	Result->SetStringField(TEXT("locator"), Locator);
	if (bExists)
	{
		Result->SetBoolField(TEXT("visible"), Element->IsVisible());
		Result->SetStringField(TEXT("text"), Element->GetText().ToString());
		const FVector2D Position = Element->GetAbsolutePosition();
		const FVector2D Size = Element->GetSize();
		Result->SetStringField(TEXT("position"), FString::Printf(TEXT("%s,%s"), *FString::SanitizeFloat(Position.X), *FString::SanitizeFloat(Position.Y)));
		Result->SetStringField(TEXT("size"), FString::Printf(TEXT("%s x %s"), *FString::SanitizeFloat(Size.X), *FString::SanitizeFloat(Size.Y)));
	}
	else
	{
		Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No widget matched locator '%s'"), *Locator));
	}
	return Result;
}

// ---------------------------------------------------------------------------
// automation_driver_destroy
//
// Disables the module (restoring the editor's normal Slate input path) and
// drops the driver. Refusing to destroy a driver that was never created keeps
// the vocabulary honest instead of reporting a cleanup that did nothing.
// ---------------------------------------------------------------------------
TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleAutomationDriverDestroy(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	if (!GActiveDriver.IsValid())
	{
		Result->SetBoolField(TEXT("destroyed"), false);
		Result->SetStringField(TEXT("reason"), TEXT("No active automation driver to destroy"));
		return Result;
	}

	IAutomationDriverModule& Module = FModuleManager::LoadModuleChecked<IAutomationDriverModule>(TEXT("AutomationDriver"));
	// Order matters: the driver's internals reference the automated platform
	// application the module installs. Tearing the module down first leaves the
	// driver's internal references dangling - run 20261206_0229 crashed with an
	// access violation inside AutomationDriver.dll while Reset() released the
	// driver after Disable() had already dropped the application. Drop the
	// driver first so its destructor runs while the application is alive.
	GActiveDriver.Reset();
	Module.Disable();

	Result->SetBoolField(TEXT("destroyed"), true);
	Result->SetStringField(TEXT("note"), TEXT("Slate input routing restored"));
	return Result;
}
