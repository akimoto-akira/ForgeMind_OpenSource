// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// Editor session commands (YDoc UE 5.0 common ground contract, section 4).
//
// ir_list_steps / ir_set_step_param / ir_add_step / ir_remove_step /
// ir_move_step: the
// shared editor-mode entry that addresses pipeline steps by editor-only
// stepId. The commands mutate the in-memory pipeline, then push it through
// the registry as a mode=update apply - the domain handler re-executes,
// replaces the snapshot and refreshes the cache. An execution failure (an
// unknown op, a missing layer, a bad seed...) happens BEFORE the snapshot is
// replaced, so a refused edit leaves both snapshot and asset untouched.

#include "ForgeMindBridgeClient.h"
#include "IR/ForgeMindSnapshotStore.h"
#include "IR/ForgeMindIRHandler.h"

#include "AssetRegistry/AssetRegistryModule.h"
#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"

namespace
{
	/**
	 * Canonical pipeline op vocabulary + per-op allowed parameter keys
	 * (snake_case, image authoring DSL syntax doc section 3.3). The executor refuses
	 * unknown ops with E001; this table lets ir_add_step refuse a bad step
	 * before any re-apply attempt.
	 */
	const TMap<FString, TArray<FString>>& ImageOpParams()
	{
		static const TMap<FString, TArray<FString>> Table = {
			{ TEXT("source"), { TEXT("path"), TEXT("source_hash"), TEXT("position"), TEXT("scale"), TEXT("name") } },
			{ TEXT("fill_rect"), { TEXT("rect"), TEXT("color"), TEXT("name") } },
			{ TEXT("draw_rect"), { TEXT("rect"), TEXT("color"), TEXT("thickness"), TEXT("name") } },
			{ TEXT("draw_line"), { TEXT("from"), TEXT("to"), TEXT("color"), TEXT("thickness"), TEXT("name") } },
			{ TEXT("draw_triangle"), { TEXT("points"), TEXT("color"), TEXT("name") } },
			{ TEXT("draw_ellipse"), { TEXT("center"), TEXT("radius"), TEXT("segments"), TEXT("color"), TEXT("fill"), TEXT("name") } },
			{ TEXT("draw_polygon"), { TEXT("points"), TEXT("color"), TEXT("fill"), TEXT("name") } },
			{ TEXT("gradient"), { TEXT("type"), TEXT("from"), TEXT("to"), TEXT("stops"), TEXT("name") } },
			{ TEXT("noise"), { TEXT("type"), TEXT("seed"), TEXT("scale"), TEXT("octaves"), TEXT("name") } },
			{ TEXT("voronoi"), { TEXT("seed"), TEXT("scale"), TEXT("feature"), TEXT("name") } },
			{ TEXT("poisson_scatter"), { TEXT("count"), TEXT("seed"), TEXT("radius_range"), TEXT("aspect_range"), TEXT("shape"), TEXT("name") } },
			{ TEXT("height_field"), { TEXT("source"), TEXT("profile"), TEXT("edge_falloff"), TEXT("name") } },
			{ TEXT("height_to_normal"), { TEXT("source"), TEXT("strength"), TEXT("name") } },
			{ TEXT("channel_pack"), { TEXT("r"), TEXT("g"), TEXT("b"), TEXT("a"), TEXT("name") } },
			{ TEXT("blend"), { TEXT("base"), TEXT("layer"), TEXT("mask"), TEXT("blend_mode"), TEXT("opacity") } },
			{ TEXT("text"), { TEXT("text"), TEXT("font_path"), TEXT("font_hash"), TEXT("size"), TEXT("color"), TEXT("position"), TEXT("name") } },
			{ TEXT("map"), { TEXT("role"), TEXT("source"), TEXT("srgb"), TEXT("compression"), TEXT("suffix") } }
		};
		return Table;
	}

	/**
	 * Modeling (hard-surface) op vocabulary + per-op allowed parameter keys
	 * (hard-surface modeling requirements doc section 1.3, modeling DSL syntax doc section 3.2). Mirrors the translator's
	 * ModelingTranslator.Ops table. op names do not collide with the image set,
	 * so both tables feed one shared bounded-vocabulary gate.
	 */
	const TMap<FString, TArray<FString>>& ModelingOpParams()
	{
		static const TMap<FString, TArray<FString>> Table = {
			// 16 primitives (Sculta 1:1, requirement §1.1). "m" = material slot
			// index stamped onto every face the instruction creates (default 0);
			// face -> slot mapping lands in the IR and is queryable.
			{ TEXT("box"), { TEXT("size"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("cylinder"), { TEXT("radius"), TEXT("height"), TEXT("segments"), TEXT("axis"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("cone"), { TEXT("r0"), TEXT("r1"), TEXT("height"), TEXT("segments"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("sphere"), { TEXT("radius"), TEXT("segments"), TEXT("rings"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("icosphere"), { TEXT("radius"), TEXT("subdiv"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("torus"), { TEXT("radius"), TEXT("tube"), TEXT("segments"), TEXT("rings"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("pipe"), { TEXT("outer_radius"), TEXT("inner_radius"), TEXT("height"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("revolve"), { TEXT("profile"), TEXT("segments"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("extrude2d"), { TEXT("outer"), TEXT("z0"), TEXT("z1"), TEXT("holes"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("rotation") } },
			{ TEXT("loft"), { TEXT("sections"), TEXT("t"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("sheet"), { TEXT("grid"), TEXT("t"), TEXT("closed"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("gear"), { TEXT("teeth"), TEXT("module"), TEXT("height"), TEXT("bore"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("arc_tube"), { TEXT("center"), TEXT("rx"), TEXT("rz"), TEXT("start"), TEXT("end"), TEXT("radius"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("tube"), { TEXT("path"), TEXT("radius"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("thread"), { TEXT("r0"), TEXT("r1"), TEXT("pitch"), TEXT("turns"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			{ TEXT("text3d"), { TEXT("text"), TEXT("height"), TEXT("depth"), TEXT("m"), TEXT("name"), TEXT("location"), TEXT("z0"), TEXT("rotation") } },
			// boolean / geometry / transform (requirement §1.3)
			{ TEXT("add"), { TEXT("target"), TEXT("at"), TEXT("on") } },
			{ TEXT("cut"), { TEXT("target"), TEXT("at"), TEXT("on") } },
			{ TEXT("intersect"), { TEXT("target"), TEXT("on") } },
			{ TEXT("bevel"), { TEXT("edges"), TEXT("width"), TEXT("segments"), TEXT("on") } },
			{ TEXT("extrude"), { TEXT("faces"), TEXT("depth"), TEXT("on") } },
			{ TEXT("inset"), { TEXT("faces"), TEXT("amount"), TEXT("depth"), TEXT("on") } },
			{ TEXT("array"), { TEXT("count"), TEXT("step"), TEXT("on") } },
			{ TEXT("radial"), { TEXT("count"), TEXT("radius"), TEXT("axis"), TEXT("on") } },
			{ TEXT("mirror"), { TEXT("axis"), TEXT("on") } },
			{ TEXT("move"), { TEXT("x"), TEXT("y"), TEXT("z"), TEXT("on") } },
			{ TEXT("rot"), { TEXT("rx"), TEXT("ry"), TEXT("rz"), TEXT("on") } },
			{ TEXT("scale"), { TEXT("sx"), TEXT("sy"), TEXT("sz"), TEXT("on") } },
			{ TEXT("align"), { TEXT("axis"), TEXT("mode"), TEXT("value"), TEXT("on") } },
			{ TEXT("on_base"), { TEXT("base"), TEXT("on") } },
			{ TEXT("align_z0"), { TEXT("z"), TEXT("on") } },
			{ TEXT("shell"), { TEXT("thickness"), TEXT("open_top"), TEXT("on") } },
			{ TEXT("subsurf"), { TEXT("levels"), TEXT("crease"), TEXT("on") } },
			{ TEXT("solidify"), { TEXT("thickness"), TEXT("offset"), TEXT("open_top"), TEXT("on") } },
			{ TEXT("deform"), { TEXT("type"), TEXT("axis"), TEXT("angle"), TEXT("factor"), TEXT("subdivs"), TEXT("path"), TEXT("corners"), TEXT("on") } },
			{ TEXT("bezier"), { TEXT("name"), TEXT("points"), TEXT("segs") } },
			{ TEXT("nurbs"), { TEXT("name"), TEXT("points"), TEXT("degree"), TEXT("segs"), TEXT("weights") } },
			{ TEXT("sweep"), { TEXT("profile"), TEXT("path"), TEXT("scale_end"), TEXT("twist"), TEXT("closed"), TEXT("on"), TEXT("name") } },
			// UV / normal / material
			{ TEXT("unwrap"), { TEXT("angle"), TEXT("margin"), TEXT("on") } },
			{ TEXT("tangents"), { TEXT("mode"), TEXT("origin"), TEXT("axis"), TEXT("on") } },
			{ TEXT("smooth"), { TEXT("angle"), TEXT("weighted"), TEXT("on") } },
			{ TEXT("flat"), { TEXT("on") } },
			{ TEXT("mat"), { TEXT("name"), TEXT("color"), TEXT("metallic"), TEXT("roughness"), TEXT("alpha"), TEXT("emissive"), TEXT("transmission"), TEXT("double_sided"), TEXT("faces"), TEXT("tag"), TEXT("on") } },
			{ TEXT("color"), { TEXT("r"), TEXT("g"), TEXT("b"), TEXT("a"), TEXT("on") } },
			{ TEXT("vcolor"), { TEXT("color"), TEXT("low"), TEXT("high"), TEXT("axis"), TEXT("sun"), TEXT("shadow"), TEXT("ambient"), TEXT("steps"), TEXT("ao"), TEXT("faces"), TEXT("multiply"), TEXT("on") } },
			{ TEXT("v_color"), { TEXT("color"), TEXT("low"), TEXT("high"), TEXT("axis"), TEXT("sun"), TEXT("shadow"), TEXT("ambient"), TEXT("steps"), TEXT("ao"), TEXT("faces"), TEXT("multiply"), TEXT("on") } },
			// mesh processing
			{ TEXT("remesh"), { TEXT("voxel_size"), TEXT("on") } },
			{ TEXT("decimate"), { TEXT("ratio"), TEXT("faces"), TEXT("on") } },
			{ TEXT("bisect"), { TEXT("normal"), TEXT("offset"), TEXT("clear_inner"), TEXT("on") } },
			// scene / unit / query
			{ TEXT("load"), { TEXT("path"), TEXT("yup"), TEXT("frames"), TEXT("name") } },
			{ TEXT("load_scene"), { TEXT("path"), TEXT("yup"), TEXT("frames") } },
			{ TEXT("load_solid"), { TEXT("path"), TEXT("yup"), TEXT("frames"), TEXT("name") } },
			{ TEXT("group"), { TEXT("path"), TEXT("name") } },
			{ TEXT("place"), { TEXT("mesh"), TEXT("location"), TEXT("rotation"), TEXT("scale"), TEXT("parent"), TEXT("collision") } },
			{ TEXT("del"), { TEXT("name") } },
			{ TEXT("inst"), { TEXT("proto"), TEXT("at"), TEXT("rot"), TEXT("scale"), TEXT("group"), TEXT("name") } },
			{ TEXT("pivot"), { TEXT("mode"), TEXT("point"), TEXT("on") } },
			{ TEXT("decal_anchor"), { TEXT("name"), TEXT("size"), TEXT("at"), TEXT("normal"), TEXT("up"), TEXT("mode"), TEXT("on") } },
			{ TEXT("units"), { TEXT("unit") } },
			{ TEXT("clearance"), { TEXT("a"), TEXT("b") } },
			{ TEXT("section"), { TEXT("part"), TEXT("z") } },
			{ TEXT("features"), { TEXT("part") } },
		};
		return Table;
	}

	/** Shared bounded vocabulary: image ops + modeling ops (no name collisions). */
	const TArray<FString>* FindOpParams(const FString& Op)
	{
		if (const TArray<FString>* Image = ImageOpParams().Find(Op)) return Image;
		if (const TArray<FString>* Modeling = ModelingOpParams().Find(Op)) return Modeling;
		return nullptr;
	}

	bool IsKnownOp(const FString& Op)
	{
		return FindOpParams(Op) != nullptr;
	}

	/**
	 * Builds one asset IR object from the edited snapshot and pushes it
	 * through the registry as mode=update. Returns the registry's per-asset
	 * result ({success, error?, errorCode?, cacheHash, ...}).
	 *
	 * bSave=false keeps the re-apply in memory: the live editor panel writes
	 * back on every drag tick and only persists the package once the widget
	 * reports the edit as finished.
	 */
	TSharedPtr<FJsonObject> ReapplyFromSnapshot(const TSharedRef<FJsonObject>& Snapshot, bool bSave)
	{
		TSharedRef<FJsonObject> AssetIR = MakeShared<FJsonObject>();
		FString AssetType;
		Snapshot->TryGetStringField(TEXT("assetType"), AssetType);
		AssetIR->SetStringField(TEXT("assetType"), AssetType);
		FString Path;
		Snapshot->TryGetStringField(TEXT("path"), Path);
		AssetIR->SetStringField(TEXT("path"), Path);
		FString Version;
		if (!Snapshot->TryGetStringField(TEXT("version"), Version) || Version.IsEmpty())
		{
			// The apply shell validates the IR version against the bridge's
			// major.minor - a snapshot without one re-applies as the current
			// bridge version.
			Version = ForgeMindIR::BridgeVersion();
		}
		AssetIR->SetStringField(TEXT("version"), Version);
		AssetIR->SetStringField(TEXT("mode"), TEXT("update"));
		AssetIR->SetBoolField(TEXT("compile"), false);
		AssetIR->SetBoolField(TEXT("save"), bSave);

		TSharedRef<FJsonObject> Definition = MakeShared<FJsonObject>();
		const TSharedPtr<FJsonObject>* Canvas = nullptr;
		if (Snapshot->TryGetObjectField(TEXT("canvas"), Canvas) && Canvas->IsValid())
		{
			Definition->SetObjectField(TEXT("canvas"), Canvas->ToSharedRef());
		}
		const TSharedPtr<FJsonObject>* Output = nullptr;
		if (Snapshot->TryGetObjectField(TEXT("output"), Output) && Output->IsValid())
		{
			Definition->SetObjectField(TEXT("output"), Output->ToSharedRef());
		}
		const TArray<TSharedPtr<FJsonValue>>* Pipeline = nullptr;
		if (Snapshot->TryGetArrayField(TEXT("pipeline"), Pipeline))
		{
			// Editor-only stepId stays out of the applied definition.
			TArray<TSharedPtr<FJsonValue>> Clean;
			for (const TSharedPtr<FJsonValue>& StepValue : *Pipeline)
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
			Definition->SetField(TEXT("pipeline"), MakeShared<FJsonValueArray>(Clean));
		}
		const TArray<TSharedPtr<FJsonValue>>* Sources = nullptr;
		if (Snapshot->TryGetArrayField(TEXT("sources"), Sources))
		{
			Definition->SetField(TEXT("sources"), MakeShared<FJsonValueArray>(*Sources));
		}
		const TArray<TSharedPtr<FJsonValue>>* Maps = nullptr;
		if (Snapshot->TryGetArrayField(TEXT("maps"), Maps))
		{
			Definition->SetField(TEXT("maps"), MakeShared<FJsonValueArray>(*Maps));
		}
		// Settings live on the snapshot (asset-level material / collision
		// bindings). Carry them back into the re-applied definition, otherwise
		// the first ir_add_step after create silently clears them while a
		// single-shot DSL apply keeps them.
		const TSharedPtr<FJsonObject>* SnapshotSettings = nullptr;
		if (Snapshot->TryGetObjectField(TEXT("settings"), SnapshotSettings)
			&& SnapshotSettings != nullptr && SnapshotSettings->IsValid())
		{
			Definition->SetObjectField(TEXT("settings"), SnapshotSettings->ToSharedRef());
		}
		AssetIR->SetObjectField(TEXT("definition"), Definition);

		// The editor panel calls this path directly (not through a server
		// command), so the built-in handler table may still be empty:
		// ApplyBatch / ReadIR register it themselves, ApplySingle does not.
		FForgeMindIRRegistry::Get().RegisterBuiltinHandlers();

		return FForgeMindIRRegistry::Get().ApplySingle(AssetIR, Version);
	}
}

// ---------------------------------------------------------------------------
// ir_list_steps
// ---------------------------------------------------------------------------

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleIrListSteps(const TSharedPtr<FJsonObject>& Payload)
{
	TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

	FString AssetPath;
	if (!Payload.IsValid()
		|| (!Payload->TryGetStringField(TEXT("path"), AssetPath)
			&& !Payload->TryGetStringField(TEXT("assetPath"), AssetPath)) || AssetPath.IsEmpty())
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), TEXT("Required field: path (asset path)"));
		return Result;
	}

	FString Domain;
	if (!Payload->TryGetStringField(TEXT("domain"), Domain) || Domain.IsEmpty())
	{
		Domain = FForgeMindSnapshotStore::DomainRootImaging();
	}
	FString LoadError;
	TSharedPtr<FJsonObject> Snapshot = FForgeMindSnapshotStore::LoadSnapshot(
		Domain, AssetPath, LoadError);
	if (!Snapshot.IsValid())
	{
		Result->SetBoolField(TEXT("found"), false);
		Result->SetStringField(TEXT("reason"), LoadError);
		return Result;
	}

	const TArray<TSharedPtr<FJsonValue>>* Pipeline = nullptr;
	Snapshot->TryGetArrayField(TEXT("pipeline"), Pipeline);
	TArray<TSharedPtr<FJsonValue>> Steps;
	for (const TSharedPtr<FJsonValue>& StepValue : (Pipeline ? *Pipeline : TArray<TSharedPtr<FJsonValue>>()))
	{
		if (StepValue->AsObject().IsValid())
		{
			Steps.Add(StepValue);
		}
	}

	Result->SetBoolField(TEXT("found"), true);
	Result->SetNumberField(TEXT("count"), Steps.Num());
	Result->SetField(TEXT("steps"), MakeShared<FJsonValueArray>(Steps));
	return Result;
}

namespace
{
	/** Shared mutate-and-reapply body for the three mutating commands. */
	TSharedPtr<FJsonObject> MutateSteps(const TSharedPtr<FJsonObject>& Payload, const FString& Flag,
		const TFunction<bool(TArray<TSharedPtr<FJsonValue>>& Pipeline, FString& OutError)>& Mutation,
		const FString& MutationErrorCode = FString())
	{
		TSharedPtr<FJsonObject> Result = MakeShared<FJsonObject>();

		FString AssetPath;
		if (!Payload.IsValid()
			|| (!Payload->TryGetStringField(TEXT("path"), AssetPath)
				&& !Payload->TryGetStringField(TEXT("assetPath"), AssetPath)) || AssetPath.IsEmpty())
		{
			Result->SetBoolField(Flag, false);
			Result->SetStringField(TEXT("reason"), TEXT("Required field: path (asset path)"));
			return Result;
		}
		// Optional domain selector: image cases default to "imaging"; modeling
		// cases pass "modeling". Without this, ir_add_step can only ever edit
		// image snapshots.
		FString Domain;
		if (!Payload->TryGetStringField(TEXT("domain"), Domain) || Domain.IsEmpty())
		{
			Domain = FForgeMindSnapshotStore::DomainRootImaging();
		}
		if (!FForgeMindSnapshotStore::SnapshotExists(Domain, AssetPath))
		{
			Result->SetBoolField(Flag, false);
			Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("No editor-state snapshot for '%s' - apply the asset first"), *AssetPath));
			return Result;
		}

		FString LoadError;
		TSharedPtr<FJsonObject> Snapshot = FForgeMindSnapshotStore::LoadSnapshot(
			Domain, AssetPath, LoadError);
		if (!Snapshot.IsValid())
		{
			Result->SetBoolField(Flag, false);
			Result->SetStringField(TEXT("reason"), LoadError);
			return Result;
		}

		const TArray<TSharedPtr<FJsonValue>>* PipelinePtr = nullptr;
		Snapshot->TryGetArrayField(TEXT("pipeline"), PipelinePtr);
		TArray<TSharedPtr<FJsonValue>> Pipeline = PipelinePtr ? *PipelinePtr : TArray<TSharedPtr<FJsonValue>>();
		// Editor step ids are stripped before re-apply and never persisted in
		// modeling snapshots. Restore the same step-<1-based index> convention
		// that ir_list_steps reports so all mutating commands can address them.
		for (int32 Index = 0; Index < Pipeline.Num(); ++Index)
		{
			TSharedPtr<FJsonObject> Step = Pipeline[Index]->AsObject();
			if (Step.IsValid() && !Step->HasField(TEXT("stepId")))
			{
				Step->SetStringField(TEXT("stepId"), FString::Printf(TEXT("step-%d"), Index + 1));
			}
		}

		FString MutationError;
		if (!Mutation(Pipeline, MutationError))
		{
			Result->SetBoolField(Flag, false);
			Result->SetStringField(TEXT("reason"), MutationError);
			// Mutations that reject on whitelist grounds must carry the same
			// machine-readable code as the executor's E001 refusal, otherwise
			// a caller cannot tell "bad op" from a transport-level failure.
			if (!MutationErrorCode.IsEmpty())
			{
				Result->SetStringField(TEXT("errorCode"), MutationErrorCode);
			}
			return Result;
		}

		// Write the mutated pipeline back into the snapshot object, then let
		// the registry re-apply: an execution failure below refuses BEFORE
		// SaveSnapshot runs, so snapshot and asset stay untouched.
		Snapshot->SetField(TEXT("pipeline"), MakeShared<FJsonValueArray>(Pipeline));

		// The live editor panel passes save=false while a value is dragged;
		// the snapshot itself is always rewritten by the executor.
		bool bSave = true;
		Payload->TryGetBoolField(TEXT("save"), bSave);

		const TSharedPtr<FJsonObject> ApplyResult = ReapplyFromSnapshot(Snapshot.ToSharedRef(), bSave);
		bool bOk = false;
		if (ApplyResult.IsValid())
		{
			ApplyResult->TryGetBoolField(TEXT("success"), bOk);
		}
		if (!bOk)
		{
			Result->SetBoolField(Flag, false);
			FString ApplyError;
			FString ErrorCode;
			ApplyResult->TryGetStringField(TEXT("error"), ApplyError);
			ApplyResult->TryGetStringField(TEXT("errorCode"), ErrorCode);
			Result->SetStringField(TEXT("reason"), FString::Printf(TEXT("Re-apply refused the edited pipeline: %s"), *ApplyError));
			if (!ErrorCode.IsEmpty())
			{
				Result->SetStringField(TEXT("errorCode"), ErrorCode);
			}
			return Result;
		}

		Result->SetBoolField(Flag, true);
		Result->SetStringField(TEXT("path"), AssetPath);
		// Forward the executor's cache evidence (cacheHash etc.) so the caller
		// can confirm the rebuild actually happened.
		for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : ApplyResult->Values)
		{
			if (Pair.Key != TEXT("success") && Pair.Key != TEXT("assetType") && Pair.Key != TEXT("path") && Pair.Key != TEXT("mode"))
			{
				Result->SetField(Pair.Key, Pair.Value);
			}
		}
		return Result;
	}
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleIrSetStepParam(const TSharedPtr<FJsonObject>& Payload)
{
	return MutateSteps(Payload, TEXT("set"), [&Payload](TArray<TSharedPtr<FJsonValue>>& Pipeline, FString& OutError)
	{
		FString StepId;
		FString Param;
		if (!Payload.IsValid()
			|| !Payload->TryGetStringField(TEXT("stepId"), StepId) || StepId.IsEmpty()
			|| !Payload->TryGetStringField(TEXT("param"), Param) || Param.IsEmpty())
		{
			OutError = TEXT("Required fields: path, stepId, param, value");
			return false;
		}

		for (const TSharedPtr<FJsonValue>& StepValue : Pipeline)
		{
			TSharedPtr<FJsonObject> Step = StepValue->AsObject();
			if (!Step.IsValid() || Step->GetStringField(TEXT("stepId")) != StepId)
			{
				continue;
			}
			const FString Op = Step->GetStringField(TEXT("op"));
			const TArray<FString>* Allowed = FindOpParams(Op);
			if (Allowed == nullptr)
			{
				OutError = FString::Printf(TEXT("Unknown op '%s' on %s"), *Op, *StepId);
				return false;
			}
			bool bKnown = false;
			for (const FString& Key : *Allowed)
			{
				if (Key == Param)
				{
					bKnown = true;
					break;
				}
			}
			if (!bKnown)
			{
				OutError = FString::Printf(TEXT("'%s' is not a parameter of op '%s' (allowed: %s)"), *Param, *Op, *FString::Join(*Allowed, TEXT(", ")));
				return false;
			}			const TSharedPtr<FJsonValue> Value = Payload->TryGetField(TEXT("value"));
			if (!Value.IsValid())
			{
				OutError = TEXT("Required field: value");
				return false;
			}
			Step->SetField(Param, Value);
			return true;
		}
		OutError = FString::Printf(TEXT("No step with stepId '%s' (list via ir_list_steps)"), *StepId);
		return false;
	}, TEXT("E001"));
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleIrAddStep(const TSharedPtr<FJsonObject>& Payload)
{
	return MutateSteps(Payload, TEXT("added"), [&Payload](TArray<TSharedPtr<FJsonValue>>& Pipeline, FString& OutError)
	{
		FString Op;
		if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("op"), Op) || Op.IsEmpty())
		{
			OutError = TEXT("Required fields: op (snake_case), params (object), name; optional: afterStepId");
			return false;
		}
		if (!IsKnownOp(Op))
		{
			OutError = FString::Printf(TEXT("Unknown op '%s' - only the bounded image/modeling op sets are accepted (E001)"), *Op);
			return false;
		}
		const TArray<FString>& Allowed = *FindOpParams(Op);

		TSharedRef<FJsonObject> Step = MakeShared<FJsonObject>();
		Step->SetStringField(TEXT("op"), Op);
		const TSharedPtr<FJsonObject>* Params = nullptr;
		if (Payload->TryGetObjectField(TEXT("params"), Params) && Params->IsValid())
		{
			for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : (*Params)->Values)
			{
				const FString ParamKey = Pair.Key.ToLower();
				bool bKnown = false;
				for (const FString& Key : Allowed)
				{
					if (Key == ParamKey)
					{
						bKnown = true;
						break;
					}
				}
				if (!bKnown)
				{
					OutError = FString::Printf(TEXT("'%s' is not a parameter of op '%s' (allowed: %s)"), *Pair.Key, *Op, *FString::Join(Allowed, TEXT(", ")));
					return false;
				}
				Step->SetField(ParamKey, Pair.Value);
			}
		}
		FString Name;
		if (Payload->TryGetStringField(TEXT("name"), Name) && !Name.IsEmpty())
		{
			Step->SetStringField(TEXT("name"), Name);
		}

		// Insert after afterStepId; without one (or when it names the last
		// step), the step appends at the end of the pipeline.
		FString AfterStepId;
		Payload->TryGetStringField(TEXT("afterStepId"), AfterStepId);
		int32 InsertIndex = Pipeline.Num();
		if (!AfterStepId.IsEmpty())
		{
			bool bFound = false;
			for (int32 i = 0; i < Pipeline.Num(); ++i)
			{
				const TSharedPtr<FJsonObject> ExistingStep = Pipeline[i]->AsObject();
				if (ExistingStep.IsValid() && ExistingStep->GetStringField(TEXT("stepId")) == AfterStepId)
				{
					InsertIndex = i + 1;
					bFound = true;
					break;
				}
			}
			if (!bFound)
			{
				OutError = FString::Printf(TEXT("No step with stepId '%s' (list via ir_list_steps)"), *AfterStepId);
				return false;
			}
		}
		Pipeline.Insert(MakeShared<FJsonValueObject>(Step), InsertIndex);
		return true;
	}, TEXT("E001"));
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleIrMoveStep(const TSharedPtr<FJsonObject>& Payload)
{
	return MutateSteps(Payload, TEXT("moved"), [&Payload](TArray<TSharedPtr<FJsonValue>>& Pipeline, FString& OutError)
	{
		FString StepId;
		if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("stepId"), StepId) || StepId.IsEmpty())
		{
			OutError = TEXT("Required fields: path, stepId, toIndex");
			return false;
		}
		int32 FromIndex = INDEX_NONE;
		for (int32 i = 0; i < Pipeline.Num(); ++i)
		{
			const TSharedPtr<FJsonObject> Step = Pipeline[i]->AsObject();
			if (Step.IsValid() && Step->GetStringField(TEXT("stepId")) == StepId)
			{
				FromIndex = i;
				break;
			}
		}
		if (FromIndex == INDEX_NONE)
		{
			OutError = FString::Printf(TEXT("No step with stepId '%s' (list via ir_list_steps)"), *StepId);
			return false;
		}
		int32 ToIndex = INDEX_NONE;
		if (!Payload->TryGetNumberField(TEXT("toIndex"), ToIndex))
		{
			OutError = TEXT("Required field: toIndex (0-based position)");
			return false;
		}
		if (ToIndex < 0 || ToIndex >= Pipeline.Num())
		{
			OutError = FString::Printf(TEXT("toIndex %d is out of range (0..%d)"), ToIndex, Pipeline.Num() - 1);
			return false;
		}
		if (ToIndex == FromIndex)
		{
			return true;
		}
		const TSharedPtr<FJsonValue> Moved = Pipeline[FromIndex];
		Pipeline.RemoveAt(FromIndex);
		Pipeline.Insert(Moved, ToIndex);
		return true;
	});
}

TSharedPtr<FJsonObject> FForgeMindBridgeClient::HandleIrRemoveStep(const TSharedPtr<FJsonObject>& Payload)
{
	return MutateSteps(Payload, TEXT("removed"), [&Payload](TArray<TSharedPtr<FJsonValue>>& Pipeline, FString& OutError)
	{
		FString StepId;
		if (!Payload.IsValid() || !Payload->TryGetStringField(TEXT("stepId"), StepId) || StepId.IsEmpty())
		{
			OutError = TEXT("Required fields: path, stepId");
			return false;
		}
		for (int32 i = 0; i < Pipeline.Num(); ++i)
		{
			const TSharedPtr<FJsonObject> Step = Pipeline[i]->AsObject();
			if (Step.IsValid() && Step->GetStringField(TEXT("stepId")) == StepId)
			{
				Pipeline.RemoveAt(i);
				return true;
			}
		}
		OutError = FString::Printf(TEXT("No step with stepId '%s' (list via ir_list_steps)"), *StepId);
		return false;
	});
}
