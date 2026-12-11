// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// Instruction-level editor panel (YDoc UE 5.0 common ground contract, section 7).
//
// Opened from the content browser asset context menu for assets whose import
// source points at a .forgemind domain root. Layout is the shared skeleton:
//   left   - available commands (the domain vocabulary, one button per op)
//   middle - the decoded result of the materialised asset
//   right  - applied commands, plus an engine details view (IDetailsView)
//            bound to the selected step's parameter schema, so each value is
//            edited with its native detail widget; Remove / Refresh below
//
// Every edit goes through the same editor-session commands the bridge uses
// (ir_list_steps / ir_add_step / ir_set_step_param / ir_remove_step /
// ir_move_step) - the
// panel never writes pixels, the snapshot or the asset directly (contract 7.1).

#pragma once

#include "CoreMinimal.h"

/**
 * Opens the editor panel for one asset. Domain is an IR domain root
 * ("imaging" / "modeling" / "character"); Snapshot is the project-relative
 * import source path read from the asset.
 */
void ShowForgeMindIrEditorWindow(const FString& Domain, const FString& AssetPath, const FString& Snapshot);
