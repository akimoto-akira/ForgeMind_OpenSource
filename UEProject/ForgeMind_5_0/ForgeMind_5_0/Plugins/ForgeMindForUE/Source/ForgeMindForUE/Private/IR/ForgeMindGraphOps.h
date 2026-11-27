// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

/**
 * The graph-node engine, shared by every domain that authors blueprint graphs.
 *
 * It used to live in an anonymous namespace inside ForgeMindIR_Blueprint.cpp and was therefore
 * reachable only from the blueprint domain. The widget domain could not call it, so its create path
 * settled for creating function shells and reporting any nodes it was given as an unsupported patch -
 * which is why a Widget Blueprint authored with an event carried an event node and nothing behind it,
 * and the designer showed no wires (owner report on Umg_Gen1_A, 2026-11-22).
 *
 * The definitions stayed where they are; the namespace was simply named, and these are the entry
 * points another domain calls. One implementation, two callers - no second vocabulary for "add a node"
 * or "wire two pins", which is the trap this file exists to keep closed.
 */

#pragma once

#include "Dom/JsonValue.h"
#include "Containers/Map.h"
#include "Containers/Array.h"
#include "Containers/UnrealString.h"

#include "ForgeMindIRHandler.h"

class UBlueprint;
class UEdGraph;

namespace ForgeMindGraphOps
{
	/**
	 * Pin default values that node creation rejected and that must be replayed once the driving
	 * connections exist (wildcard pins propagate their element type through those connections, so a
	 * literal default written earlier is refused without any visible error).
	 */
	struct FDeferredPinDefault
	{
		FString Path;
		FString NodeId;
		FString Pin;
		FString Value;
	};

	/** Maps an IR node type onto the "kind" the shared node command expects. */
	FString NodeKindFromType(const FString& NodeType, const FString& NodeClass);

	/** Adds one graph node, records its real guid under the id the DSL used, and applies its pin defaults. */
	bool AddGraphNode(const FString& Path, const FString& GraphName, const TSharedPtr<FJsonObject>& Node,
		TMap<FString, FString>& DslIdToNodeId, TArray<FIRWarning>& Warnings, int32& OutNodeCount,
		TArray<FDeferredPinDefault>& OutDeferredDefaults,
		TMap<FString, TMap<FString, FString>>* DslPinRemap = nullptr);

	/** Replays, after the connections are in place, the pin defaults node creation had to defer. */
	void ApplyDeferredPinDefaults(const TArray<FDeferredPinDefault>& Deferred, TArray<FIRWarning>& Warnings);

	/** Wires the connections a graph object declares, translating DSL ids onto real node guids. */
	void ConnectGraph(const FString& Path, const TSharedPtr<FJsonObject>& GraphDef,
		const TMap<FString, FString>& DslIdToNodeId, TArray<FIRWarning>& Warnings, int32& OutConnectionCount,
		const TMap<FString, TMap<FString, FString>>* DslPinRemap = nullptr);

	/**
	 * Creates the nodes and the wires of one graph object - the whole sequence a graph needs:
	 * custom-event nodes first (they compile into UFunctions that later call nodes reference), then the
	 * remaining nodes, then the connections, then the deferred pin defaults.
	 *
	 * Both domains reach a graph through here. The blueprint domain's definition applies it to event
	 * graph pages and to pre-built function/macro shells; the widget domain applies it after it has
	 * created the function shell itself, or directly onto the default event graph for an event - which
	 * is the half that used to be missing.
	 *
	 * bCompileForCustomEvents is false when the caller has already compiled between the phases, or when
	 * the graph cannot contain custom events at all.
	 */
	void ApplyGraphBody(const FString& Path, const FString& GraphName, const TSharedPtr<FJsonObject>& Graph,
		TArray<FIRWarning>& Warnings, int32& OutNodeCount, int32& OutConnectionCount,
		bool bCompileForCustomEvents = true);
}
