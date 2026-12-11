// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// Content-browser asset context menu hook (YDoc UE 5.0 common ground contract, sections 7.2/7.3).
//
// One registration serves every IR domain: the entry is shown only when the
// selected asset's import source sits exactly under ".forgemind/<domain-root>/".
// Assets without such a source get no entry at all (the menu is not built for
// them, so nothing is greyed out).

#pragma once

#include "CoreMinimal.h"
#include "Delegates/IDelegateInstance.h"

struct FAssetData;
class FExtender;

class FForgeMindAssetMenu
{
public:
	void Register();
	void Unregister();

private:
	TSharedRef<FExtender> OnExtendAssetContextMenu(const TArray<FAssetData>& SelectedAssets);

	FDelegateHandle ExtenderHandle;
};
