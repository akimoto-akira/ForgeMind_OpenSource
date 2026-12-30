// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

// Modeling (hard-surface) domain IR handler.
// Executes a canonical pipeline (14 bounded ops) over an FDynamicMesh3 state,
// then materializes the result as a UStaticMesh. Snapshot is the single source
// of truth for get; the engine asset is only the execution product.

#include "ForgeMindIRHandler.h"
#include "ForgeMindSnapshotStore.h"
#include "ForgeMindAssetSource.h"

#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"
#include "Misc/Paths.h"
#include "Misc/FileHelper.h"
#include "Serialization/JsonSerializer.h"
#include "Engine/StaticMesh.h"
#include "Engine/Font.h"
#include "PhysicsEngine/BodySetup.h"
#include "PhysicsEngine/ConvexElem.h"
#include "Math/Matrix.h"
#include "Math/Rotator.h"
#include "Math/Quat.h"
#include "MeshDescription.h"
#include "StaticMeshAttributes.h"
#include "DynamicMesh/DynamicMesh3.h"
#include "Operations/MeshBoolean.h"
#include "Generators/MeshShapeGenerator.h"
#include "Generators/MinimalBoxMeshGenerator.h"
#include "Generators/SphereGenerator.h"
#include "Generators/StairGenerator.h"
#include "XAtlasWrapper.h"
#include "ConstrainedDelaunay2.h"
#include "Algo/Reverse.h"
#include "Misc/SecureHash.h"
#include "Fonts/CompositeFont.h"
#include "Fonts/SlateFontInfo.h"
#include "Styling/CoreStyle.h"
#include "ft2build.h"
#include FT_FREETYPE_H
#include FT_OUTLINE_H

namespace
{
	// GeometryCore / modeling types live in UE::Geometry (FDynamicMesh3,
	// FIndex3i, generators, boxes, TAxisAlignedBox3).
	using namespace UE::Geometry;

	// -----------------------------------------------------------------------
	// Numeric helpers (mirror the image executor's tolerant readers)
	// -----------------------------------------------------------------------

	double NumField(const TSharedPtr<FJsonObject>& Obj, const TCHAR* Key, double Fallback = 0.0)
	{
		double V = Fallback;
		if (Obj.IsValid() && Obj->TryGetNumberField(Key, V)) return V;
		return V;
	}

	FVector3d Vec3(const TSharedPtr<FJsonValue>& Value, FVector3d Fallback = FVector3d::Zero())
	{
		if (Value.IsValid() && Value->Type == EJson::Array)
		{
			const TArray<TSharedPtr<FJsonValue>>& A = Value->AsArray();
			if (A.Num() >= 3)
			{
				return FVector3d(A[0]->AsNumber(), A[1]->AsNumber(), A[2]->AsNumber());
			}
		}
		return Fallback;
	}

	FVector3d ObjVec3(const TSharedPtr<FJsonObject>& Obj, const TCHAR* Key, FVector3d Fallback = FVector3d::Zero())
	{
		if (!Obj.IsValid()) return Fallback;
		const TSharedPtr<FJsonValue>* V = Obj->Values.Find(Key);
		return V ? Vec3(*V, Fallback) : Fallback;
	}

	FString StrField(const TSharedPtr<FJsonObject>& Obj, const TCHAR* Key, const TCHAR* Fallback = TEXT(""))
	{
		FString V;
		if (Obj.IsValid() && Obj->TryGetStringField(Key, V)) return V;
		return Fallback;
	}

	// -----------------------------------------------------------------------
	// Per-named-object dynamic mesh state
	// -----------------------------------------------------------------------

	/** Normal shading mode (Sculta smooth/flat, applied per part or globally). */
	enum class ENormalMode : uint8 { Flat, Smooth };

	/** A script-declared normal-mode statement; empty Part => global default. */
	struct FNormalModeDecl
	{
		FString Part;                       // empty => global default for unassigned parts
		ENormalMode Mode = ENormalMode::Flat;
		double AngleDeg = 35.0;             // Smooth threshold (Sculta default 35)
		bool bWeighted = true;              // Smooth area/angle weighting
	};

	/** A script-declared tangent emission (Sculta tangents, mikk/radial). */
	struct FTangentDecl
	{
		FString Part;                       // empty => global default
		FString Mode = TEXT("mikk");        // mikk | radial
		FVector3d Origin = FVector3d::Zero();
		FVector3d Axis = FVector3d(0, 0, 1);
	};

	/**
	 * One Unwrap statement's LSCM result (Sculta unwrap_lscm: conformal charts
	 * packed into [0,1]^2). UVs[i] is atlas element i; UVTriangles[t] holds the
	 * three element indices for the t-th triangle of the target mesh's
	 * TriangleIndicesItr order (skipping triangles with deleted vertices, the
	 * same skip MaterializeStaticMesh applies).
	 */
	struct FUVUnwrapResult
	{
		TArray<FVector2f> UVs;
		TArray<FIndex3i> UVTriangles;
	};

	struct FMeshState
	{
		TMap<FString, TUniquePtr<FDynamicMesh3>> Objects;
		TArray<FString> Order; // creation order, for the final merge / materialize

		// Step-name -> triangle group ID: each step stamps the triangles it
		// creates with its own polygroup so face_set can link several steps.
		TMap<FString, int32> StepGroupIds;
		int32 NextGroupId = 1;

		// Sculta UV / normal / material declarations (component-level).
		TArray<FNormalModeDecl> NormalModes;
		TArray<FTangentDecl> Tangents;
		TMap<FString, FUVUnwrapResult> Unwraps; // part name -> LSCM result

		// Material slot index stamped by the instruction that created the part's
		// faces (param "m", default 0). The mesh is one whole; parts are face
		// structure, and every face inherits its part's slot at materialization.
		TMap<FString, int32> PartSlots;

		// Named 3D paths produced by bezier/nurbs and consumed by tube/sweep/
		// deform(curve). Path name shares the part-name namespace.
		TMap<FString, TArray<FVector3d>> Paths;

		// Creating primitive per part (box/cylinder/...) so collision can be
		// generated in the same shape family as the visible model.
		TMap<FString, FString> PartPrimitives;

		FDynamicMesh3* Find(const FString& Name) { return Objects.Contains(Name) ? Objects[Name].Get() : nullptr; }
		const FDynamicMesh3* Find(const FString& Name) const { return Objects.Contains(Name) ? Objects[Name].Get() : nullptr; }

		/** Remove a consumed boolean tool from the part set (underscore part). */
		void ConsumePart(const FString& Name)
		{
			Objects.Remove(Name);
			Order.Remove(Name);
			StepGroupIds.Remove(Name);
			PartSlots.Remove(Name);
			PartPrimitives.Remove(Name);
		}

		FDynamicMesh3* Ensure(const FString& Name)
		{
			if (FDynamicMesh3* Existing = Find(Name)) return Existing;
			TUniquePtr<FDynamicMesh3> M = MakeUnique<FDynamicMesh3>();
			FDynamicMesh3* Raw = M.Get();
			Objects.Add(Name, MoveTemp(M));
			Order.Add(Name);
			return Raw;
		}

		/** Stamp all currently-ungrouped triangles of a freshly created object. */
		void StampCreate(const FString& StepName, FDynamicMesh3& Mesh)
		{
			if (StepName.IsEmpty()) return;
			const int32 Group = NextGroupId++;
			StepGroupIds.Add(StepName, Group);
			// FDynamicMesh3.SetTriangleGroup is a no-op unless triangle groups
			// are enabled; GetTriangleGroup returns -1 before enabling.
			Mesh.EnableTriangleGroups(0);
			for (int32 T : Mesh.TriangleIndicesItr())
			{
				if (Mesh.GetTriangleGroup(T) <= 0) Mesh.SetTriangleGroup(T, Group);
			}
		}

		/**
		 * Close out the previous step: any triangle still in group 0 was
		 * created by it. Called at the top of the loop so individual op
		 * branches need no per-branch stamping code.
		 */
		void FinalizePrevStep(const FString& StepName)
		{
			if (StepName.IsEmpty()) return;
			// Only steps that actually produced new triangles own a group. A
			// later step with the same name (e.g. Bevel(On:"Box") after
			// Create(Name:"Box")) must not overwrite the create's mapping.
			bool bHasNew = false;
			for (const TPair<FString, TUniquePtr<FDynamicMesh3>>& Pair : Objects)
			{
				for (int32 T : Pair.Value->TriangleIndicesItr())
				{
					if (Pair.Value->GetTriangleGroup(T) <= 0) { bHasNew = true; break; }
				}
				if (bHasNew) break;
			}
			if (!bHasNew) return;
			const int32 Group = NextGroupId++;
			if (!StepGroupIds.Contains(StepName))
			{
				StepGroupIds.Add(StepName, Group);
			}
			for (const TPair<FString, TUniquePtr<FDynamicMesh3>>& Pair : Objects)
			{
				FDynamicMesh3& M = *Pair.Value;
				M.EnableTriangleGroups(0);
				for (int32 T : M.TriangleIndicesItr())
				{
					if (M.GetTriangleGroup(T) <= 0) M.SetTriangleGroup(T, Group);
				}
			}
		}
	};

	/** Read a JSON array field of strings. */
	TArray<FString> StringArray(const TSharedPtr<FJsonObject>& Obj, const TCHAR* Key)
	{
		TArray<FString> Out;
		const TArray<TSharedPtr<FJsonValue>>* Arr = nullptr;
		if (Obj.IsValid() && Obj->TryGetArrayField(Key, Arr) && Arr)
		{
			for (const TSharedPtr<FJsonValue>& V : *Arr)
			{
				if (V.IsValid() && V->Type == EJson::String) Out.Add(V->AsString());
			}
		}
		return Out;
	}

	// -----------------------------------------------------------------------
	// Primitive generation -> FDynamicMesh3
	// -----------------------------------------------------------------------

	FDynamicMesh3 GeneratorToMesh(FMeshShapeGenerator& Gen, const FVector3d& Translation)
	{
		Gen.Generate();
		FDynamicMesh3 Mesh;
		Mesh.EnableAttributes();
		TArray<int> Vids;
		Vids.SetNum(Gen.Vertices.Num());
		for (int32 i = 0; i < Gen.Vertices.Num(); ++i)
		{
			Vids[i] = Mesh.AppendVertex(Gen.Vertices[i] + Translation);
		}
		for (const FIndex3i& Tri : Gen.Triangles)
		{
			if (Tri.A >= 0 && Tri.B >= 0 && Tri.C >= 0
				&& Tri.A < Vids.Num() && Tri.B < Vids.Num() && Tri.C < Vids.Num())
			{
				Mesh.AppendTriangle(Vids[Tri.A], Vids[Tri.B], Vids[Tri.C]);
			}
		}
		return Mesh;
	}

	bool MakeIcosphere(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError);
	bool MakeTorus(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError);

	bool MakePipe(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError);
	bool MakeGear(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError);

	// Revolve/extrude/loft/sheet/arc-tube/thread/text3 primitives (Sculta 1:1).
	bool MakeRevolve(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location, FDynamicMesh3& Out, FString& OutError);
	bool MakeExtrude2D(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location, FDynamicMesh3& Out, FString& OutError);
	bool MakeLoft(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location, FDynamicMesh3& Out, FString& OutError);
	bool MakeSheet(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location, FDynamicMesh3& Out, FString& OutError);
	bool MakeArcTube(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location, FDynamicMesh3& Out, FString& OutError);
	bool MakeThread(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location, FDynamicMesh3& Out, FString& OutError);
	bool MakeText3D(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location, FDynamicMesh3& Out, FString& OutError);

	bool MakePrimitive(const FString& Primitive, const TSharedPtr<FJsonObject>& Params,
		const FVector3d& Location, FDynamicMesh3& Out, FString& OutError)
	{
		// size is stored as a JSON array by the translator
		double SizeArr[3] = { 100, 100, 100 };
		if (const TSharedPtr<FJsonValue>* SizeVal = Params->Values.Find(TEXT("size")))
		{
			if ((*SizeVal)->Type == EJson::Array)
			{
				const TArray<TSharedPtr<FJsonValue>>& A = (*SizeVal)->AsArray();
				for (int32 i = 0; i < 3 && i < A.Num(); ++i) SizeArr[i] = A[i]->AsNumber();
			}
		}
		const double Radius = NumField(Params, TEXT("radius"), NumField(Params, TEXT("r0"), 50));
		const double Height = NumField(Params, TEXT("height"), 100);
		const int32 Segments = FMath::Max(3, (int32)NumField(Params, TEXT("segments"), 16));

		// Sculta primitive names: box / cylinder / cone / sphere.
		if (Primitive == TEXT("box") || Primitive == TEXT("cube") || Primitive == TEXT("wall") || Primitive == TEXT("door_frame"))
		{
			FMinimalBoxMeshGenerator Gen;
			Gen.Box = FOrientedBox3d(FVector3d::Zero(), FVector3d(SizeArr[0], SizeArr[1], SizeArr[2]) * 0.5);
			Out = GeneratorToMesh(Gen, Location);
			return true;
		}
		if (Primitive == TEXT("plane"))
		{
			FMinimalBoxMeshGenerator Gen;
			Gen.Box = FOrientedBox3d(FVector3d::Zero(), FVector3d(SizeArr[0], SizeArr[1], FMath::Max(1.0, SizeArr[2])) * 0.5);
			Out = GeneratorToMesh(Gen, Location);
			return true;
		}
		if (Primitive == TEXT("sphere"))
		{
			FSphereGenerator Gen;
			Gen.Radius = Radius;
			Gen.NumPhi = Segments;
			Gen.NumTheta = FMath::Max(3, Segments / 2);
			Out = GeneratorToMesh(Gen, Location);
			return true;
		}
		if (Primitive == TEXT("stair"))
		{
			FLinearStairGenerator Gen;
			Gen.StepWidth = SizeArr[0];
			Gen.StepHeight = FMath::Max(1.0, SizeArr[2] / FMath::Max(1, (int32)NumField(Params, TEXT("steps"), 8)));
			Gen.NumSteps = FMath::Max(1, (int32)NumField(Params, TEXT("steps"), 8));
			Out = GeneratorToMesh(Gen, Location);
			return true;
		}
		if (Primitive == TEXT("cylinder") || Primitive == TEXT("cone") || Primitive == TEXT("capsule"))
		{
			// Revolve a rectangle (cylinder) or triangle (cone) around the
			// declared axis. U x V == AxisVec keeps the winding identical for
			// x / y / z so downstream booleans see a consistently oriented solid.
			const double R = Radius;
			const double TopR = (Primitive == TEXT("cone"))
				? NumField(Params, TEXT("r1"), 0.0) : R;
			const double Half = Height * 0.5;
			FVector3d AxisVec(0, 0, 1), U(1, 0, 0), V(0, 1, 0);
			const FString Axis = StrField(Params, TEXT("axis"), TEXT("z")).ToLower();
			if (Axis == TEXT("x"))
			{
				AxisVec = FVector3d(1, 0, 0); U = FVector3d(0, 1, 0); V = FVector3d(0, 0, 1);
			}
			else if (Axis == TEXT("y"))
			{
				AxisVec = FVector3d(0, 1, 0); U = FVector3d(0, 0, 1); V = FVector3d(1, 0, 0);
			}
			FDynamicMesh3 Mesh;
			Mesh.EnableAttributes();
			TArray<int> Bottom, Top;
			for (int32 i = 0; i < Segments; ++i)
			{
				const double A = 2.0 * PI * i / Segments;
				const double C = FMath::Cos(A), S = FMath::Sin(A);
				Bottom.Add(Mesh.AppendVertex(Location + U * (C * R) + V * (S * R) - AxisVec * Half));
				Top.Add(Mesh.AppendVertex(Location + U * (C * TopR) + V * (S * TopR) + AxisVec * Half));
			}
			const int32 BC = Mesh.AppendVertex(Location - AxisVec * Half);
			const int32 TC = Mesh.AppendVertex(Location + AxisVec * Half);
			for (int32 i = 0; i < Segments; ++i)
			{
				const int32 J = (i + 1) % Segments;
				// Winding flipped to match UE's screen-facing convention
				// (left-to-right, top-to-bottom) used by the engine generators.
				Mesh.AppendTriangle(Bottom[i], Top[J], Bottom[J]);
				Mesh.AppendTriangle(Bottom[i], Top[i], Top[J]);
				Mesh.AppendTriangle(BC, Bottom[i], Bottom[J]);
				if (TopR > 0) Mesh.AppendTriangle(TC, Top[J], Top[i]);
			}
			Out = MoveTemp(Mesh);
			return true;
		}
		if (Primitive == TEXT("icosphere"))
		{
			return MakeIcosphere(Params, Location, Out, OutError);
		}
		if (Primitive == TEXT("torus"))
		{
			return MakeTorus(Params, Location, Out, OutError);
		}
		if (Primitive == TEXT("pipe"))
		{
			return MakePipe(Params, Location, Out, OutError);
		}
		if (Primitive == TEXT("gear"))
		{
			return MakeGear(Params, Location, Out, OutError);
		}
		if (Primitive == TEXT("revolve")) return MakeRevolve(Params, Location, Out, OutError);
		if (Primitive == TEXT("extrude2d")) return MakeExtrude2D(Params, Location, Out, OutError);
		if (Primitive == TEXT("loft")) return MakeLoft(Params, Location, Out, OutError);
		if (Primitive == TEXT("sheet")) return MakeSheet(Params, Location, Out, OutError);
		if (Primitive == TEXT("arc_tube")) return MakeArcTube(Params, Location, Out, OutError);
		if (Primitive == TEXT("thread")) return MakeThread(Params, Location, Out, OutError);
		if (Primitive == TEXT("text3d")) return MakeText3D(Params, Location, Out, OutError);
		OutError = FString::Printf(TEXT("Unsupported primitive '%s'"), *Primitive);
		return false;
	}

	/**
	 * Icosphere (Sculta make_icosphere 1:1): the 12 vertices / 20 faces of an
	 * icosahedron, each triangle split into four per subdivision level with the
	 * new vertices pushed out to the radius (max subdiv 5 = 20480 faces).
	 * Origin-centered like every Sculta primitive, translated by Location.
	 */
	bool MakeIcosphere(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const double Radius = NumField(Params, TEXT("radius"), NumField(Params, TEXT("r0"), 50));
		if (Radius <= 0.0)
		{
			OutError = FString::Printf(TEXT("icosphere requires a positive radius (r=%f)"), Radius);
			return false;
		}
		const int32 Subdiv = FMath::Clamp((int32)NumField(Params, TEXT("subdiv"), 1), 0, 5);

		const double T = (1.0 + FMath::Sqrt(5.0)) * 0.5;
		static const FVector3d UnitVerts[12] = {
			FVector3d(-1.0,  T, 0.0), FVector3d( 1.0,  T, 0.0),
			FVector3d(-1.0, -T, 0.0), FVector3d( 1.0, -T, 0.0),
			FVector3d(0.0, -1.0,  T), FVector3d(0.0,  1.0,  T),
			FVector3d(0.0, -1.0, -T), FVector3d(0.0,  1.0, -T),
			FVector3d( T, 0.0, -1.0), FVector3d( T, 0.0,  1.0),
			FVector3d(-T, 0.0, -1.0), FVector3d(-T, 0.0,  1.0)
		};
		static const int32 Faces[20][3] = {
			{ 0, 11,  5}, { 0,  5,  1}, { 0,  1,  7}, { 0,  7, 10}, { 0, 10, 11},
			{ 1,  5,  9}, { 5, 11,  4}, {11, 10,  2}, {10,  7,  6}, { 7,  1,  8},
			{ 3,  9,  4}, { 3,  4,  2}, { 3,  2,  6}, { 3,  6,  8}, { 3,  8,  9},
			{ 4,  9,  5}, { 2,  4, 11}, { 6,  2, 10}, { 8,  6,  7}, { 9,  8,  1}
		};

		TArray<FVector3d> Verts;
		for (const FVector3d& U : UnitVerts)
		{
			Verts.Add(U.GetSafeNormal() * Radius);
		}
		TArray<FIndex3i> Tris;
		for (const int32(&Face)[3] : Faces)
		{
			Tris.Add(FIndex3i(Face[0], Face[1], Face[2]));
		}
		for (int32 Level = 0; Level < Subdiv; ++Level)
		{
			TMap<TPair<int32, int32>, int32> Mids;
			TArray<FIndex3i> Next;
			Next.Reserve(Tris.Num() * 4);
			for (const FIndex3i& Tri : Tris)
			{
				int32 Mid[3];
				for (int32 K = 0; K < 3; ++K)
				{
					const int32 A = Tri[K];
					const int32 B = Tri[(K + 1) % 3];
					const TPair<int32, int32> Key(FMath::Min(A, B), FMath::Max(A, B));
					int32* Existing = Mids.Find(Key);
					if (Existing != nullptr)
					{
						Mid[K] = *Existing;
					}
					else
					{
						// TArray::Add returns the index of the appended element.
						Mid[K] = Verts.Add((Verts[A] + Verts[B]).GetSafeNormal() * Radius);
						Mids.Add(Key, Mid[K]);
					}
				}
				Next.Add(FIndex3i(Tri.A, Mid[0], Mid[2]));
				Next.Add(FIndex3i(Tri.B, Mid[1], Mid[0]));
				Next.Add(FIndex3i(Tri.C, Mid[2], Mid[1]));
				Next.Add(FIndex3i(Mid[0], Mid[1], Mid[2]));
			}
			Tris = MoveTemp(Next);
		}

		Out.EnableAttributes();
		for (const FVector3d& V : Verts)
		{
			Out.AppendVertex(V + Location);
		}
		for (const FIndex3i& Tri : Tris)
		{
			Out.AppendTriangle(Tri.A, Tri.B, Tri.C);
		}
		return true;
	}

	/**
	 * Torus (Sculta torus(R,r,segs,rings)): parametric ring around Z.
	 * u = major angle [0,2pi), v = tube angle [0,2pi);
	 * P = ((R + r*cos v)*cos u, (R + r*cos v)*sin u, r*sin v).
	 * Origin-centered like every Sculta primitive, translated by Location.
	 */
	bool MakeTorus(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const double R = NumField(Params, TEXT("radius"), 50.0);
		const double r = NumField(Params, TEXT("tube"), 10.0);
		const int32 Segments = FMath::Clamp((int32)NumField(Params, TEXT("segments"), 32), 3, 256);
		const int32 Rings = FMath::Clamp((int32)NumField(Params, TEXT("rings"), 16), 3, 256);
		if (R <= 0.0 || r <= 0.0)
		{
			OutError = FString::Printf(TEXT("torus requires positive radius/tube (R=%f, r=%f)"), R, r);
			return false;
		}

		Out.EnableAttributes();
		TArray<int> Verts;
		Verts.Reserve(Segments * Rings);
		for (int32 i = 0; i < Segments; ++i)
		{
			const double U = 2.0 * PI * i / Segments;
			const double CU = FMath::Cos(U), SU = FMath::Sin(U);
			for (int32 j = 0; j < Rings; ++j)
			{
				const double V = 2.0 * PI * j / Rings;
				const double CV = FMath::Cos(V), SV = FMath::Sin(V);
				const double RingRadius = R + r * CV;
				Verts.Add(Out.AppendVertex(Location + FVector3d(RingRadius * CU, RingRadius * SU, r * SV)));
			}
		}
		for (int32 i = 0; i < Segments; ++i)
		{
			const int32 INext = (i + 1) % Segments;
			for (int32 j = 0; j < Rings; ++j)
			{
				const int32 JNext = (j + 1) % Rings;
				const int32 A = i * Rings + j;
				const int32 B = INext * Rings + j;
				const int32 C = INext * Rings + JNext;
				const int32 D = i * Rings + JNext;
				// UE front faces are clockwise viewed from outside, so the
				// right-hand cross (GetTriNormal) points inward. This winding
				// matches FSphereGenerator and the cylinder construction.
				Out.AppendTriangle(A, C, B);
				Out.AppendTriangle(A, D, C);
			}
		}
		return true;
	}

	/**
	 * Pipe (Sculta make_pipe 1:1): hollow cylinder aligned with Z, centered at
	 * the origin (z in [-h/2, +h/2]) and translated by Location. Genus-1
	 * manifold without booleans: outer wall (outward normal), inner bore
	 * (outward from the solid, i.e. toward the axis), top annulus (+Z), bottom
	 * annulus (-Z). The statement carries no segments knob; the kernel default
	 * is 32 (clamped [3,128]). Winding matches the engine generators (UE
	 * clockwise front faces: right-hand cross normal points inward).
	 */
	bool MakePipe(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const double ROut = NumField(Params, TEXT("outer_radius"), 30.0);
		const double RIn = NumField(Params, TEXT("inner_radius"), 20.0);
		const double Height = NumField(Params, TEXT("height"), 100.0);
		if (ROut <= 0.0 || RIn <= 0.0 || RIn >= ROut)
		{
			OutError = FString::Printf(TEXT("pipe requires 0 < inner_radius (%f) < outer_radius (%f)"), RIn, ROut);
			return false;
		}
		if (Height <= 0.0)
		{
			OutError = FString::Printf(TEXT("pipe height must be positive (%f)"), Height);
			return false;
		}

		const int32 Segs = FMath::Clamp(32, 3, 128);
		const double Half = Height * 0.5;
		Out.EnableAttributes();
		TArray<int> OuterBottom, OuterTop, InnerBottom, InnerTop;
		OuterBottom.Reserve(Segs); OuterTop.Reserve(Segs);
		InnerBottom.Reserve(Segs); InnerTop.Reserve(Segs);
		for (int32 i = 0; i < Segs; ++i)
		{
			const double A = 2.0 * PI * i / Segs;
			const FVector3d Dir(FMath::Cos(A), FMath::Sin(A), 0);
			OuterBottom.Add(Out.AppendVertex(Location + Dir * ROut + FVector3d(0, 0, -Half)));
			OuterTop.Add(Out.AppendVertex(Location + Dir * ROut + FVector3d(0, 0, Half)));
			InnerBottom.Add(Out.AppendVertex(Location + Dir * RIn + FVector3d(0, 0, -Half)));
			InnerTop.Add(Out.AppendVertex(Location + Dir * RIn + FVector3d(0, 0, Half)));
		}
		for (int32 i = 0; i < Segs; ++i)
		{
			const int32 J = (i + 1) % Segs;
			// UE front faces are clockwise viewed from outside, so swap each
			// triangle from the right-hand-outward order to the engine order
			// (right-hand cross points into the solid). Matches FSphereGenerator
			// and the cylinder construction.
			// Outer wall
			Out.AppendTriangle(OuterBottom[i], OuterTop[J], OuterBottom[J]);
			Out.AppendTriangle(OuterBottom[i], OuterTop[i], OuterTop[J]);
			// Inner bore (toward the Z axis)
			Out.AppendTriangle(InnerBottom[J], InnerTop[i], InnerBottom[i]);
			Out.AppendTriangle(InnerBottom[J], InnerTop[J], InnerTop[i]);
			// Top annulus (+Z)
			Out.AppendTriangle(OuterTop[i], InnerTop[J], OuterTop[J]);
			Out.AppendTriangle(OuterTop[i], InnerTop[i], InnerTop[J]);
			// Bottom annulus (-Z)
			Out.AppendTriangle(OuterBottom[J], InnerBottom[i], OuterBottom[i]);
			Out.AppendTriangle(OuterBottom[J], InnerBottom[J], InnerBottom[i]);
		}
		return true;
	}


	/**
	 * Gear (Sculta gear(teeth, module, height, bore)): parametric spur gear
	 * centered at the origin (z in [-h/2, +h/2]), translated by Location.
	 * Pitch radius = module*teeth/2; addendum = module (tip), dedendum =
	 * 1.25*module (root). Each tooth is a 4-point trapezoid (root/tip/tip/root)
	 * on the outer profile; the central bore is an inner ring. The profile is
	 * extruded along Z with top/bottom annuli. Genus-1 manifold, no booleans.
	 * Winding follows UE's clockwise front faces (right-hand cross inward).
	 */
	bool MakeGear(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const int32 Teeth = FMath::Clamp((int32)NumField(Params, TEXT("teeth"), 18), 4, 512);
		const double Module = FMath::Max(0.01, NumField(Params, TEXT("module"), 4.0));
		const double Height = NumField(Params, TEXT("height"), 20.0);
		const double Bore = FMath::Max(0.0, NumField(Params, TEXT("bore"), 0.0));
		if (Height <= 0.0)
		{
			OutError = FString::Printf(TEXT("gear height must be positive (%f)"), Height);
			return false;
		}

		const double PitchR = Module * Teeth * 0.5;
		const double TipR = PitchR + Module;
		const double RootR = FMath::Max(0.01, PitchR - 1.25 * Module);
		if (Bore >= RootR)
		{
			OutError = FString::Printf(TEXT("gear bore (%f) must be smaller than root radius (%f)"), Bore, RootR);
			return false;
		}

		// Outer profile: four points per tooth (root, tip, tip, root).
		const int32 N = Teeth * 4;
		const double Half = Height * 0.5;
		TArray<FVector2d> Profile;
		Profile.Reserve(N);
		for (int32 t = 0; t < Teeth; ++t)
		{
			const double Base = 2.0 * PI * t / Teeth;
			const double Step = 2.0 * PI / Teeth;
			// Angles within a tooth: root start, tip start, tip end, root end.
			const double Angles[4] = { Base, Base + Step * 0.20, Base + Step * 0.55, Base + Step * 0.75 };
			const double Radii[4] = { RootR, TipR, TipR, RootR };
			for (int32 k = 0; k < 4; ++k)
			{
				Profile.Add(FVector2d(Radii[k] * FMath::Cos(Angles[k]), Radii[k] * FMath::Sin(Angles[k])));
			}
		}

		Out.EnableAttributes();
		TArray<int> OuterBottom, OuterTop, InnerBottom, InnerTop;
		OuterBottom.Reserve(N); OuterTop.Reserve(N);
		InnerBottom.Reserve(N); InnerTop.Reserve(N);
		for (int32 i = 0; i < N; ++i)
		{
			const FVector2d& P = Profile[i];
			OuterBottom.Add(Out.AppendVertex(Location + FVector3d(P.X, P.Y, -Half)));
			OuterTop.Add(Out.AppendVertex(Location + FVector3d(P.X, P.Y, Half)));
			const FVector2d Dir = P.GetSafeNormal();
			InnerBottom.Add(Out.AppendVertex(Location + FVector3d(Dir.X * Bore, Dir.Y * Bore, -Half)));
			InnerTop.Add(Out.AppendVertex(Location + FVector3d(Dir.X * Bore, Dir.Y * Bore, Half)));
		}
		for (int32 i = 0; i < N; ++i)
		{
			const int32 J = (i + 1) % N;
			// Outer wall: right-hand cross points inward (UE front face).
			Out.AppendTriangle(OuterBottom[i], OuterTop[J], OuterBottom[J]);
			Out.AppendTriangle(OuterBottom[i], OuterTop[i], OuterTop[J]);
			// Inner bore (toward the axis).
			Out.AppendTriangle(InnerBottom[J], InnerTop[i], InnerBottom[i]);
			Out.AppendTriangle(InnerBottom[J], InnerTop[J], InnerTop[i]);
			// Top annulus (+Z).
			Out.AppendTriangle(OuterTop[i], InnerTop[J], OuterTop[J]);
			Out.AppendTriangle(OuterTop[i], InnerTop[i], InnerTop[J]);
			// Bottom annulus (-Z).
			Out.AppendTriangle(OuterBottom[J], InnerBottom[i], OuterBottom[i]);
			Out.AppendTriangle(OuterBottom[J], InnerBottom[J], InnerBottom[i]);
		}
		return true;
	}


	// -----------------------------------------------------------------------
	// Parametric Sculta primitives: profile/extrude/loft/sheet/arc/thread/text.
	// All mesh generation uses UE winding (clockwise front faces: the right-
	// hand cross normal points into the solid), matching the engine generators.
	// -----------------------------------------------------------------------

	/** Parse a JSON array of 2D points [[x,y],...] into a polyline. */
	static TArray<FVector2d> ParsePoints2D(const TSharedPtr<FJsonValue>& Value)
	{
		TArray<FVector2d> Out;
		if (!Value.IsValid() || Value->Type != EJson::Array) return Out;
		for (const TSharedPtr<FJsonValue>& P : Value->AsArray())
		{
			if (P.IsValid() && P->Type == EJson::Array)
			{
				const TArray<TSharedPtr<FJsonValue>>& A = P->AsArray();
				if (A.Num() >= 2) Out.Add(FVector2d(A[0]->AsNumber(), A[1]->AsNumber()));
			}
		}
		return Out;
	}

	/** Parse a JSON array of 3D points [[x,y,z],...]. */
	static TArray<FVector3d> ParsePoints3D(const TSharedPtr<FJsonValue>& Value)
	{
		TArray<FVector3d> Out;
		if (!Value.IsValid() || Value->Type != EJson::Array) return Out;
		for (const TSharedPtr<FJsonValue>& P : Value->AsArray())
		{
			if (P.IsValid()) Out.Add(Vec3(P));
		}
		return Out;
	}

	/** Resolve a tube/sweep path: inline [[x,y,z],...] array or a named 3D path. */
	static bool ResolvePath3D(const TSharedPtr<FJsonObject>& Step, const FMeshState& State,
		const TCHAR* Op, TArray<FVector3d>& OutPath, FString& OutError)
	{
		const TSharedPtr<FJsonValue>* PathVal = Step->Values.Find(TEXT("path"));
		TArray<FVector3d> Inline = ParsePoints3D(PathVal ? *PathVal : nullptr);
		if (Inline.Num() >= 2)
		{
			OutPath = MoveTemp(Inline);
			return true;
		}
		const FString PathName = StrField(Step, TEXT("path"));
		const TArray<FVector3d>* Named = State.Paths.Find(PathName);
		if (Named != nullptr && Named->Num() >= 2)
		{
			OutPath = *Named;
			return true;
		}
		OutError = FString::Printf(TEXT("%s references unknown path '%s'"), Op, *PathName);
		return false;
	}

	/**
	 * Extrude a closed 2D polygon (with optional holes) into a solid prism.
	 * Caps are triangulated as a fan from each ring's centroid (convex-safe);
	 * side walls connect consecutive ring vertices. Winding is engine-style.
	 */
	static void ExtrudePolygon(FDynamicMesh3& Out, const TArray<FVector2d>& Ring,
		double Z0, double Z1, const FVector3d& Location)
	{
		if (Ring.Num() < 3) return;
		const int32 N = Ring.Num();
		TArray<int> Bottom, Top;
		for (int32 i = 0; i < N; ++i)
		{
			Bottom.Add(Out.AppendVertex(Location + FVector3d(Ring[i].X, Ring[i].Y, Z0)));
			Top.Add(Out.AppendVertex(Location + FVector3d(Ring[i].X, Ring[i].Y, Z1)));
		}
		const int32 BC = Out.AppendVertex(Location + FVector3d(0, 0, Z0));
		const int32 TC = Out.AppendVertex(Location + FVector3d(0, 0, Z1));
		for (int32 i = 0; i < N; ++i)
		{
			const int32 J = (i + 1) % N;
			// Side wall (right-hand cross inward).
			Out.AppendTriangle(Bottom[i], Top[J], Bottom[J]);
			Out.AppendTriangle(Bottom[i], Top[i], Top[J]);
			// Top cap (+Z faces outward; right-hand cross inward = -Z).
			Out.AppendTriangle(TC, Top[J], Top[i]);
			// Bottom cap (-Z faces outward; right-hand cross inward = +Z).
			Out.AppendTriangle(BC, Bottom[i], Bottom[J]);
		}
	}

	/** Revolve a 2D (r,z) profile around Z with Segments steps. */
	bool MakeRevolve(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const TSharedPtr<FJsonValue>* PVal = Params->Values.Find(TEXT("profile"));
		const TArray<FVector2d> Profile = ParsePoints2D(PVal ? *PVal : nullptr);
		if (Profile.Num() < 2)
		{
			OutError = TEXT("revolve requires a profile with at least 2 points");
			return false;
		}
		const int32 Segments = FMath::Clamp((int32)NumField(Params, TEXT("segments"), 32), 3, 256);
		const int32 N = Profile.Num();
		Out.EnableAttributes();
		TArray<TArray<int>> Rings;
		Rings.SetNum(N);
		for (int32 i = 0; i < N; ++i)
		{
			Rings[i].SetNum(Segments);
			for (int32 s = 0; s < Segments; ++s)
			{
				const double A = 2.0 * PI * s / Segments;
				const double R = FMath::Max(0.0, Profile[i].X);
				Rings[i][s] = Out.AppendVertex(Location + FVector3d(R * FMath::Cos(A), R * FMath::Sin(A), Profile[i].Y));
			}
		}
		for (int32 i = 0; i < N - 1; ++i)
		{
			for (int32 s = 0; s < Segments; ++s)
			{
				const int32 NS = (s + 1) % Segments;
				Out.AppendTriangle(Rings[i][s], Rings[i + 1][NS], Rings[i][NS]);
				Out.AppendTriangle(Rings[i][s], Rings[i + 1][s], Rings[i + 1][NS]);
			}
		}
		return true;
	}

	/** Extrude a 2D outline with optional holes between z0 and z1. */
	bool MakeExtrude2D(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const TSharedPtr<FJsonValue>* OVal = Params->Values.Find(TEXT("outer"));
		const TArray<FVector2d> Outer = ParsePoints2D(OVal ? *OVal : nullptr);
		if (Outer.Num() < 3)
		{
			OutError = TEXT("extrude2d requires an outer polygon with at least 3 points");
			return false;
		}
		const double Z0 = NumField(Params, TEXT("z0"), 0.0);
		const double Z1 = NumField(Params, TEXT("z1"), 20.0);
		Out.EnableAttributes();
		ExtrudePolygon(Out, Outer, Z0, Z1, Location);
		// Holes: [[x,y],...] arrays; cut each as a reversed-orientation inner prism.
		const TSharedPtr<FJsonValue>* HVal = Params->Values.Find(TEXT("holes"));
		if (HVal && (*HVal)->Type == EJson::Array)
		{
			for (const TSharedPtr<FJsonValue>& Hole : (*HVal)->AsArray())
			{
				const TArray<FVector2d> Ring = ParsePoints2D(Hole);
				if (Ring.Num() >= 3) ExtrudePolygon(Out, Ring, Z0, Z1, Location);
			}
		}
		return true;
	}

	/** Loft several (z, [x,y]...) sections into a connected solid surface. */
	bool MakeLoft(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const TSharedPtr<FJsonValue>* SVal = Params->Values.Find(TEXT("sections"));
		if (!SVal || (*SVal)->Type != EJson::Array)
		{
			OutError = TEXT("loft requires a sections array");
			return false;
		}
		TArray<TArray<FVector3d>> Sections;
		for (const TSharedPtr<FJsonValue>& Sec : (*SVal)->AsArray())
		{
			if (!Sec.IsValid() || Sec->Type != EJson::Array) continue;
			const TArray<TSharedPtr<FJsonValue>>& SA = Sec->AsArray();
			if (SA.Num() < 2) continue;
			const double Z = SA[0]->AsNumber();
			TArray<FVector3d> Ring;
			for (int32 k = 1; k < SA.Num(); ++k)
			{
				const TArray<FVector2d> P = ParsePoints2D(SA[k]);
				for (const FVector2d& Q : P) Ring.Add(FVector3d(Q.X, Q.Y, Z));
			}
			if (Ring.Num() >= 3) Sections.Add(Ring);
		}
		if (Sections.Num() < 2)
		{
			OutError = TEXT("loft requires at least 2 valid sections");
			return false;
		}
		Out.EnableAttributes();
		const int32 N = Sections[0].Num();
		TArray<TArray<int>> Rings;
		Rings.SetNum(Sections.Num());
		for (int32 i = 0; i < Sections.Num(); ++i)
		{
			Rings[i].SetNum(Sections[i].Num());
			for (int32 k = 0; k < Sections[i].Num(); ++k)
			{
				Rings[i][k] = Out.AppendVertex(Location + Sections[i][k]);
			}
		}
		for (int32 i = 0; i < Sections.Num() - 1; ++i)
		{
			const int32 Cnt = FMath::Min(Rings[i].Num(), Rings[i + 1].Num());
			for (int32 k = 0; k < Cnt; ++k)
			{
				const int32 KN = (k + 1) % Cnt;
				Out.AppendTriangle(Rings[i][k], Rings[i + 1][KN], Rings[i][KN]);
				Out.AppendTriangle(Rings[i][k], Rings[i + 1][k], Rings[i + 1][KN]);
			}
		}
		(void)N;
		return true;
	}

	/** Sheet: a grid of 3D points; closed=true welds boundary into a slab via T. */
	bool MakeSheet(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const TSharedPtr<FJsonValue>* GVal = Params->Values.Find(TEXT("grid"));
		if (!GVal || (*GVal)->Type != EJson::Array)
		{
			OutError = TEXT("sheet requires a grid array");
			return false;
		}
		const bool bClosed = StrField(Params, TEXT("closed"), TEXT("true")).ToLower() == TEXT("true");
		const double Thick = NumField(Params, TEXT("t"), 0.0);

		// A sheet grid is a list of rows of 3D points. The Sculta form is a
		// single row holding one closed outline (e.g. a 4-point ground quad);
		// multi-row grids are connected as a lattice. Both are triangulated
		// then optionally extruded along Z by "t" to give the sheet thickness.
		TArray<TArray<FVector3d>> Grid;
		for (const TSharedPtr<FJsonValue>& Row : (*GVal)->AsArray())
		{
			const TArray<FVector3d> P = ParsePoints3D(Row);
			if (P.Num() >= 2) Grid.Add(P);
		}
		if (Grid.Num() == 0)
		{
			OutError = TEXT("sheet grid has no valid rows");
			return false;
		}

		Out.EnableAttributes();
		TArray<TArray<int>> Verts;
		Verts.SetNum(Grid.Num());
		for (int32 r = 0; r < Grid.Num(); ++r)
		{
			Verts[r].SetNum(Grid[r].Num());
			for (int32 c = 0; c < Grid[r].Num(); ++c)
			{
				Verts[r][c] = Out.AppendVertex(Location + Grid[r][c]);
			}
		}
		auto Quad = [&](int A, int B, int C, int D)
		{
			Out.AppendTriangle(A, B, C);
			Out.AppendTriangle(A, C, D);
		};
		if (Grid.Num() == 1)
		{
			// Single outline: fan-triangulate from the first vertex. A closed
			// outline connects the last vertex back to the first.
			const TArray<int>& Row = Verts[0];
			const int32 Count = Row.Num() + (bClosed ? 1 : 0);
			for (int32 k = 1; k + 1 < Count; ++k)
			{
				Out.AppendTriangle(Row[0], Row[k % Row.Num()], Row[(k + 1) % Row.Num()]);
			}
		}
		else
		{
			for (int32 r = 0; r < Grid.Num() - 1; ++r)
			{
				const int32 Cnt = FMath::Min(Verts[r].Num(), Verts[r + 1].Num());
				for (int32 c = 0; c < Cnt - 1; ++c)
				{
					Quad(Verts[r][c], Verts[r + 1][c], Verts[r + 1][c + 1], Verts[r][c + 1]);
				}
			}
		}

		// Extrude the sheet surface by "t" along Z to form a solid slab.
		if (Thick > 0.0)
		{
			// Duplicate the just-created surface vertices, shifted by +t/2,
			// and move the originals to -t/2 so the sheet is centered.
			const int32 BaseCount = Out.MaxVertexID();
			TArray<int> Originals;
			for (int32 V = 0; V <= BaseCount; ++V)
			{
				if (Out.IsVertex(V)) Originals.Add(V);
			}
			TMap<int, int> TopOf;
			for (int32 V : Originals)
			{
				FVector3d P = Out.GetVertex(V);
				Out.SetVertex(V, P + FVector3d(0, 0, -Thick * 0.5));
				TopOf.Add(V, Out.AppendVertex(P + FVector3d(0, 0, Thick * 0.5)));
			}
			// Side walls along the outline boundary (single outline case).
			if (Grid.Num() == 1)
			{
				const TArray<int>& Row = Verts[0];
				const int32 Count = Row.Num() + (bClosed ? 1 : 0);
				for (int32 k = 0; k + 1 < Count; ++k)
				{
					const int A = Row[k % Row.Num()], B = Row[(k + 1) % Row.Num()];
					Out.AppendTriangle(A, TopOf[B], B);
					Out.AppendTriangle(A, TopOf[A], TopOf[B]);
				}
			}
		}
		return true;
	}

	/** Arc tube: sweep a circular section along an elliptical XZ arc. */
	bool MakeArcTube(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const FVector3d Center = ObjVec3(Params, TEXT("center"));
		const double Rx = FMath::Max(0.01, NumField(Params, TEXT("rx"), 50.0));
		const double Rz = FMath::Max(0.01, NumField(Params, TEXT("rz"), 105.0));
		const double Start = NumField(Params, TEXT("start"), -90.0);
		const double End = NumField(Params, TEXT("end"), 90.0);
		const double Radius = FMath::Max(0.01, NumField(Params, TEXT("radius"), 4.0));
		const int32 Steps = 32, Ring = 8;
		Out.EnableAttributes();
		TArray<TArray<int>> Rings;
		Rings.SetNum(Steps);
		for (int32 s = 0; s < Steps; ++s)
		{
			const double T = (double)s / (Steps - 1);
			const double Ang = FMath::DegreesToRadians(FMath::Lerp(Start, End, T));
			const FVector3d C = Center + FVector3d(Rx * FMath::Cos(Ang), 0, Rz * FMath::Sin(Ang));
			Rings[s].SetNum(Ring);
			for (int32 k = 0; k < Ring; ++k)
			{
				const double V = 2.0 * PI * k / Ring;
				Rings[s][k] = Out.AppendVertex(Location + C + FVector3d(Radius * FMath::Cos(V), Radius * FMath::Sin(V), 0));
			}
		}
		for (int32 s = 0; s < Steps - 1; ++s)
		{
			for (int32 k = 0; k < Ring; ++k)
			{
				const int32 KN = (k + 1) % Ring;
				Out.AppendTriangle(Rings[s][k], Rings[s + 1][KN], Rings[s][KN]);
				Out.AppendTriangle(Rings[s][k], Rings[s + 1][k], Rings[s + 1][KN]);
			}
		}
		return true;
	}

	/** Thread: a helical tube between r0 and r1 over Turns at Pitch. */
	bool MakeThread(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const double R0 = FMath::Max(0.01, NumField(Params, TEXT("r0"), 12.0));
		const double R1 = FMath::Max(0.01, NumField(Params, TEXT("r1"), 12.0));
		const double Pitch = FMath::Max(0.01, NumField(Params, TEXT("pitch"), 2.5));
		const double Turns = FMath::Max(0.1, NumField(Params, TEXT("turns"), 6.0));
		const double Thick = FMath::Min(1.0, Pitch * 0.35);
		const int32 Steps = FMath::Clamp((int32)(Turns * 24), 24, 2048), Ring = 8;
		Out.EnableAttributes();
		TArray<TArray<int>> Rings;
		Rings.SetNum(Steps);
		for (int32 s = 0; s < Steps; ++s)
		{
			const double T = (double)s / (Steps - 1);
			const double Ang = 2.0 * PI * Turns * T;
			const double R = FMath::Lerp(R0, R1, T);
			const FVector3d C(R * FMath::Cos(Ang), R * FMath::Sin(Ang), Pitch * Turns * T);
			Rings[s].SetNum(Ring);
			for (int32 k = 0; k < Ring; ++k)
			{
				const double V = 2.0 * PI * k / Ring;
				Rings[s][k] = Out.AppendVertex(Location + C + FVector3d(Thick * FMath::Cos(V), 0, Thick * FMath::Sin(V)));
			}
		}
		for (int32 s = 0; s < Steps - 1; ++s)
		{
			for (int32 k = 0; k < Ring; ++k)
			{
				const int32 KN = (k + 1) % Ring;
				Out.AppendTriangle(Rings[s][k], Rings[s + 1][KN], Rings[s][KN]);
				Out.AppendTriangle(Rings[s][k], Rings[s + 1][k], Rings[s + 1][KN]);
			}
		}
		return true;
	}

	/**
	 * Text3D: real UE font-asset glyph rendering via FreeType outline extraction.
	 * Font is an execution-side policy (not in IR): the engine default
	 * /Engine/EngineFonts/Roboto UFont is used, including its CompositeFont
	 * fallback faces so CJK glyphs resolve. Glyph contours are grouped by
	 * containment (outer + holes) and triangulated with the engine's
	 * constrained Delaunay, then extruded. "rotation" (rx,ry,rz degrees,
	 * default 0) orients the result.
	 */
	bool MakeText3D(const TSharedPtr<FJsonObject>& Params, const FVector3d& Location,
		FDynamicMesh3& Out, FString& OutError)
	{
		const FString Text = StrField(Params, TEXT("text"));
		if (Text.IsEmpty())
		{
			OutError = TEXT("text3d requires non-empty text");
			return false;
		}
		const double Height = FMath::Max(0.1, NumField(Params, TEXT("height"), 40.0));
		const double Depth = FMath::Max(0.1, NumField(Params, TEXT("depth"), 8.0));
		const FVector3d RotDeg = ObjVec3(Params, TEXT("rotation"), FVector3d::Zero());

#if !WITH_FREETYPE
		OutError = TEXT("text3d requires a FreeType-enabled build");
		return false;
#else
		UFont* Font = LoadObject<UFont>(nullptr, TEXT("/Engine/EngineFonts/Roboto"));
		if (Font == nullptr)
		{
			OutError = TEXT("text3d default font '/Engine/EngineFonts/Roboto' could not be loaded");
			return false;
		}

		// Collect every font file from UE font assets. The Roboto UFont has no
		// CJK face of its own - UE's default composite font (FCoreStyle) carries
		// the runtime fallback faces (DroidSansFallback etc.) via its last-resort
		// font. Both are UE-managed font assets, not external file paths.
		TArray<FString> FontFiles;
		const auto AddComposite = [&FontFiles](const FCompositeFont* CF)
		{
			if (CF == nullptr) return;
			const auto AddTF = [&FontFiles](const FTypeface& TF)
			{
				for (const FTypefaceEntry& E : TF.Fonts)
				{
					const FString F = E.Font.GetFontFilename();
					if (!F.IsEmpty()) FontFiles.Add(F);
				}
			};
			AddTF(CF->DefaultTypeface);
			AddTF(CF->FallbackTypeface.Typeface);
			for (const FCompositeSubFont& Sub : CF->SubTypefaces) AddTF(Sub.Typeface);
		};
		AddComposite(&Font->CompositeFont);
		const FSlateFontInfo DefaultFont = FCoreStyle::GetDefaultFontStyle(TEXT("Regular"), 12);
		AddComposite(DefaultFont.GetCompositeFont());
		if (FontFiles.Num() == 0)
		{
			OutError = TEXT("text3d default font has no font files");
			return false;
		}

		FT_Library Library = nullptr;
		if (FT_Init_FreeType(&Library) != 0)
		{
			OutError = TEXT("text3d FreeType init failed");
			return false;
		}
		struct FFaceHolder { FT_Face Face = nullptr; };
		TArray<FFaceHolder> Faces;
		for (const FString& File : FontFiles)
		{
			FT_Face Face = nullptr;
			if (FT_New_Face(Library, TCHAR_TO_UTF8(*FPaths::ConvertRelativePathToFull(File)), 0, &Face) == 0)
			{
				FT_Set_Pixel_Sizes(Face, 0, 64);
				Faces.Add({ Face });
			}
		}
		if (Faces.Num() == 0)
		{
			FT_Done_FreeType(Library);
			OutError = TEXT("text3d could not open any font file from the default font asset");
			return false;
		}

		struct FOutlineCtx
		{
			TArray<TArray<FVector2d>> Contours;
			TArray<FVector2d> Current;
			FVector2d Last;
			static FVector2d P(const FT_Vector* V) { return FVector2d(V->x / 64.0, V->y / 64.0); }
			static int Move(const FT_Vector* To, void* U)
			{
				FOutlineCtx* C = static_cast<FOutlineCtx*>(U);
				if (C->Current.Num() >= 3) C->Contours.Add(C->Current);
				C->Current.Reset(); C->Current.Add(P(To)); C->Last = P(To); return 0;
			}
			static int Line(const FT_Vector* To, void* U)
			{
				FOutlineCtx* C = static_cast<FOutlineCtx*>(U);
				C->Current.Add(P(To)); C->Last = P(To); return 0;
			}
			static int Conic(const FT_Vector* Ctrl, const FT_Vector* To, void* U)
			{
				FOutlineCtx* C = static_cast<FOutlineCtx*>(U);
				const FVector2d A = C->Last, B = P(Ctrl), D = P(To);
				for (int32 i = 1; i <= 6; ++i)
				{
					const double T = i / 6.0, W = 1.0 - T;
					C->Current.Add(A * (W * W) + B * (2 * W * T) + D * (T * T));
				}
				C->Last = D; return 0;
			}
			static int Cubic(const FT_Vector* C1, const FT_Vector* C2, const FT_Vector* To, void* U)
			{
				FOutlineCtx* C = static_cast<FOutlineCtx*>(U);
				const FVector2d A = C->Last, B = P(C1), D = P(C2), E = P(To);
				for (int32 i = 1; i <= 8; ++i)
				{
					const double T = i / 8.0, W = 1.0 - T;
					C->Current.Add(A * (W*W*W) + B * (3*W*W*T) + D * (3*W*T*T) + E * (T*T*T));
				}
				C->Last = E; return 0;
			}
		};

		FT_Outline_Funcs Funcs;
		Funcs.move_to = &FOutlineCtx::Move; Funcs.line_to = &FOutlineCtx::Line;
		Funcs.conic_to = &FOutlineCtx::Conic; Funcs.cubic_to = &FOutlineCtx::Cubic;
		Funcs.shift = 0; Funcs.delta = 0;

		struct FGlyphData { TArray<TArray<FVector2d>> Contours; double Advance; };
		TArray<FGlyphData> Glyphs;
		for (TCHAR Ch : Text)
		{
			// Pick the first face that maps this codepoint (Roboto -> fallback CJK).
			FT_Face UseFace = nullptr;
			for (FFaceHolder& H : Faces)
			{
				if (FT_Get_Char_Index(H.Face, static_cast<FT_ULong>(Ch)) != 0) { UseFace = H.Face; break; }
			}
			if (UseFace == nullptr) continue; // absent from all asset faces - no fake box
			if (FT_Load_Glyph(UseFace, FT_Get_Char_Index(UseFace, static_cast<FT_ULong>(Ch)),
				FT_LOAD_NO_BITMAP | FT_LOAD_NO_HINTING) != 0) continue;
			FOutlineCtx O;
			if (FT_Outline_Decompose(&UseFace->glyph->outline, &Funcs, &O) != 0) continue;
			if (O.Current.Num() >= 3) O.Contours.Add(O.Current);
			// Contour-less glyphs (space) are kept advance-only so spacing
			// survives; the emit loop just moves the cursor for them.
			FGlyphData G;
			G.Contours = MoveTemp(O.Contours);
			G.Advance = UseFace->glyph->advance.x / 64.0;
			Glyphs.Add(MoveTemp(G));
		}
		for (FFaceHolder& H : Faces) FT_Done_Face(H.Face);
		FT_Done_FreeType(Library);
		if (Glyphs.Num() == 0)
		{
			OutError = TEXT("text3d produced no glyph outlines from the font asset");
			return false;
		}

		// Signed area of a contour (>0 CCW in Y-up; magnitude ranks containment
		// candidates, sign normalizes the outer polygon for triangulation).
		const auto SignedArea = [](const TArray<FVector2d>& P) -> double
		{
			double A = 0.0;
			for (int32 i = 0; i < P.Num(); ++i)
			{
				const FVector2d& V0 = P[i], &V1 = P[(i + 1) % P.Num()];
				A += V0.X * V1.Y - V1.X * V0.Y;
			}
			return 0.5 * A;
		};

		// Containment test (ray crossing), font-convention agnostic.
		const auto PointInContour = [](const TArray<FVector2d>& C, const FVector2d& P) -> bool
		{
			bool bInside = false;
			const int32 N = C.Num();
			for (int32 i = 0, J = N - 1; i < N; J = i++)
			{
				if ((C[i].Y > P.Y) != (C[J].Y > P.Y)
					&& P.X < (C[J].X - C[i].X) * (P.Y - C[i].Y) / (C[J].Y - C[i].Y) + C[i].X)
				{
					bInside = !bInside;
				}
			}
			return bInside;
		};

		// Font em height in outline units; scale so cap spans "height" on Z.
		double MinY = TNumericLimits<double>::Max(), MaxY = TNumericLimits<double>::Lowest();
		for (const FGlyphData& G : Glyphs)
			for (const TArray<FVector2d>& C : G.Contours)
				for (const FVector2d& P : C) { MinY = FMath::Min(MinY, P.Y); MaxY = FMath::Max(MaxY, P.Y); }
		const double Scale = Height / FMath::Max(1e-4, MaxY - MinY);
		const double HalfD = Depth * 0.5;
		const FQuat Rot = FRotator(RotDeg.Y, RotDeg.Z, RotDeg.X).Quaternion(); // pitch, yaw, roll

		Out.EnableAttributes();
		double Cursor = 0.0;
		for (const FGlyphData& G : Glyphs)
		{
			const int32 NumContours = G.Contours.Num();
			if (NumContours == 0)
			{
				Cursor += G.Advance; // advance-only glyph (space), keeps spacing
				continue;
			}

			// Group contours font-convention-agnostically: a contour contained
			// in another is a hole of the smallest containing contour; every
			// other contour is an outer (i/j-style glyphs get two outers).
			TArray<double> AbsArea;
			AbsArea.SetNumUninitialized(NumContours);
			for (int32 ci = 0; ci < NumContours; ++ci) AbsArea[ci] = FMath::Abs(SignedArea(G.Contours[ci]));
			TArray<int32> Parent;
			Parent.Init(-1, NumContours);
			for (int32 ci = 0; ci < NumContours; ++ci)
			{
				for (int32 cj = 0; cj < NumContours; ++cj)
				{
					if (cj == ci || AbsArea[cj] <= AbsArea[ci]) continue;
					if (PointInContour(G.Contours[cj], G.Contours[ci][0])
						&& (Parent[ci] == -1 || AbsArea[cj] < AbsArea[Parent[ci]]))
					{
						Parent[ci] = cj;
					}
				}
			}

			for (int32 ci = 0; ci < NumContours; ++ci)
			{
				if (Parent[ci] != -1) continue; // hole, triangulated with its parent

				// Robust triangulation: outer (normalized CCW) + holes via the
				// engine's constrained Delaunay - no hand-rolled bridging.
				TArray<FVector2d> OuterPts = G.Contours[ci];
				if (SignedArea(OuterPts) < 0.0)
				{
					Algo::Reverse(OuterPts); // normalize outer to CCW for CDT
				}
				FGeneralPolygon2d GPoly;
				GPoly.SetOuter(TPolygon2<double>(OuterPts));
				for (int32 cj = 0; cj < NumContours; ++cj)
				{
					if (Parent[cj] != ci) continue;
					// Holes must wind opposite the outer (outer CCW -> hole CW),
					// or the constrained triangulation fills them instead of
					// cutting them out (e.g. the counter of 'O').
					TArray<FVector2d> HolePts = G.Contours[cj];
					if (SignedArea(HolePts) > 0.0)
					{
						Algo::Reverse(HolePts);
					}
					GPoly.AddHole(TPolygon2<double>(HolePts));
				}
				TArray<TVector2<double>> Verts;
				const TArray<FIndex3i> Tris = ConstrainedDelaunayTriangulateWithVertices(GPoly, Verts);
				if (Tris.Num() == 0) continue;

				TArray<int> Front, Back;
				Front.Reserve(Verts.Num()); Back.Reserve(Verts.Num());
				for (const TVector2<double>& P : Verts)
				{
					// Visual orientation: glyph X -> world X, glyph Y -> world Z
					// (height), extrusion along world Y. Front face toward -Y.
					FVector3d V = FVector3d((Cursor + P.X) * Scale, -HalfD, (P.Y - MinY) * Scale);
					Front.Add(Out.AppendVertex(Location + Rot.RotateVector(V)));
					V = FVector3d((Cursor + P.X) * Scale, HalfD, (P.Y - MinY) * Scale);
					Back.Add(Out.AppendVertex(Location + Rot.RotateVector(V)));
				}
				for (const FIndex3i& T : Tris)
				{
					// Flip caps: right-hand cross must face out of the solid.
					Out.AppendTriangle(Front[T.A], Front[T.B], Front[T.C]);
					Out.AppendTriangle(Back[T.B], Back[T.A], Back[T.C]);
				}

				// Side walls along the triangulation's boundary edges (used by
				// exactly one triangle), keeping their CCW orientation from the
				// input outer polygon.
				TMap<uint64, int32> EdgeCount;
				TMap<uint64, FIndex2i> EdgeOriented;
				const auto EdgeKey = [](int32 A, int32 B) -> uint64
				{
					return (static_cast<uint64>(static_cast<uint32>(FMath::Min(A, B))) << 32)
						| static_cast<uint32>(FMath::Max(A, B));
				};
				for (const FIndex3i& T : Tris)
				{
					const FIndex2i Corners[3] = { FIndex2i(T.A, T.B), FIndex2i(T.B, T.C), FIndex2i(T.C, T.A) };
					for (const FIndex2i& E : Corners)
					{
						const uint64 Key = EdgeKey(E.A, E.B);
						EdgeCount.FindOrAdd(Key) += 1;
						if (!EdgeOriented.Contains(Key))
						{
							EdgeOriented.Add(Key, E);
						}
					}
				}
				for (const TPair<uint64, int32>& BE : EdgeCount)
				{
					if (BE.Value != 1) continue;
					const FIndex2i& E = EdgeOriented[BE.Key];
					// Flip side walls: right-hand cross must face out of the solid.
					Out.AppendTriangle(Front[E.A], Back[E.B], Front[E.B]);
					Out.AppendTriangle(Front[E.A], Back[E.A], Back[E.B]);
				}
			}
			Cursor += G.Advance;
		}
		return Out.TriangleCount() > 0;
#endif
	}

	// -----------------------------------------------------------------------
	// Real geometry operators (FDynamicMesh3 in-place)
	// -----------------------------------------------------------------------

	/** One 1-to-4 triangle subdivision via edge midpoints. */
	void SubdivideOnce(FDynamicMesh3& Mesh)
	{
		// Snapshot triangle corner IDs + positions before mutating topology.
		struct FTriSnapshot { int32 Id; int32 A, B, C; FVector3d PA, PB, PC; };
		TArray<FTriSnapshot> Snapshot;
		for (int32 T : Mesh.TriangleIndicesItr())
		{
			const FIndex3i Tri = Mesh.GetTriangle(T);
			FTriSnapshot Snap;
			Snap.Id = T; Snap.A = Tri.A; Snap.B = Tri.B; Snap.C = Tri.C;
			Snap.PA = Mesh.GetVertex(Tri.A); Snap.PB = Mesh.GetVertex(Tri.B); Snap.PC = Mesh.GetVertex(Tri.C);
			Snapshot.Add(Snap);
		}
		for (const FTriSnapshot& S : Snapshot)
		{
			Mesh.RemoveTriangle(S.Id);
			const int32 AB = Mesh.AppendVertex((S.PA + S.PB) * 0.5);
			const int32 BC = Mesh.AppendVertex((S.PB + S.PC) * 0.5);
			const int32 CA = Mesh.AppendVertex((S.PC + S.PA) * 0.5);
			Mesh.AppendTriangle(S.A, AB, CA);
			Mesh.AppendTriangle(AB, S.B, BC);
			Mesh.AppendTriangle(CA, BC, S.C);
			Mesh.AppendTriangle(AB, BC, CA);
		}
	}

	/**
	 * Mirror a mesh across an axis plane and union the reflected copy into it.
	 * Uses AppendVertex(source, id) so new vertex IDs are tracked exactly.
	 */
	void MirrorMesh(FDynamicMesh3& Mesh, const FString& Axis)
	{
		const int32 NumVerts = Mesh.MaxVertexID();
		TArray<int> MirrorVid;
		MirrorVid.SetNum(NumVerts);
		for (int32 V = 0; V < NumVerts; ++V)
		{
			MirrorVid[V] = -1;
			if (!Mesh.IsVertex(V)) continue;
			FVector3d P = Mesh.GetVertex(V);
			if (Axis == TEXT("x")) P.X = -P.X;
			else if (Axis == TEXT("y")) P.Y = -P.Y;
			else P.Z = -P.Z;
			MirrorVid[V] = Mesh.AppendVertex(P);
		}
		TArray<FIndex3i> Tris;
		for (int32 T : Mesh.TriangleIndicesItr()) Tris.Add(Mesh.GetTriangle(T));
		for (const FIndex3i& Tri : Tris)
		{
			if (MirrorVid[Tri.A] < 0 || MirrorVid[Tri.B] < 0 || MirrorVid[Tri.C] < 0) continue;
			Mesh.AppendTriangle(MirrorVid[Tri.A], MirrorVid[Tri.C], MirrorVid[Tri.B]);
		}
	}

	/** Append a translated/rotated copy of Source into Dest; returns nothing. */
	void AppendTransformedCopy(FDynamicMesh3& Dest, const FDynamicMesh3& Source, const FMatrix& Xform)
	{
		TArray<int> NewVid;
		NewVid.SetNum(Source.MaxVertexID());
		for (int32 V = 0; V < Source.MaxVertexID(); ++V)
		{
			NewVid[V] = -1;
			if (!Source.IsVertex(V)) continue;
			NewVid[V] = Dest.AppendVertex(Xform.TransformPosition(FVector(Source.GetVertex(V))));
		}
		for (int32 T : Source.TriangleIndicesItr())
		{
			const FIndex3i Tri = Source.GetTriangle(T);
			if (NewVid[Tri.A] >= 0 && NewVid[Tri.B] >= 0 && NewVid[Tri.C] >= 0)
			{
				Dest.AppendTriangle(NewVid[Tri.A], NewVid[Tri.B], NewVid[Tri.C]);
			}
		}
	}

	/**
	 * LSCM unwrap of one part (Sculta unwrap_lscm contract: conformal charts
	 * packed into [0,1]^2). Runs UE 5.0's official xatlas wrapper
	 * (GeometryAlgorithms, OpenNL LSCM parameterization + atlas packing).
	 * margin is Sculta's pack margin relative to [0,1]; xatlas pads in pixels,
	 * so the packing resolution is pinned and the margin translates into
	 * padding pixels. xatlas exposes no dihedral-angle seam threshold, so the
	 * declared angle stays IR-carried semantic truth and is not consumed here
	 * (the implementation path must not enter IR semantics).
	 */
	bool ComputeUnwrapUVs(const FDynamicMesh3& Mesh, double Margin, FUVUnwrapResult& Out,
		FString& OutError)
	{
		if (Mesh.VertexCount() == 0 || Mesh.TriangleCount() == 0)
		{
			OutError = TEXT("target mesh has no geometry");
			return false;
		}

		// Compact vertex/index buffers: xatlas requires dense IDs regardless of
		// the live mesh's deleted elements. The index buffer order matches
		// TriangleIndicesItr (skipping triangles with deleted vertices) - the
		// same order MaterializeStaticMesh walks, so UVTriangles[t] aligns with
		// the t-th triangle it materializes.
		TMap<int32, int32> MeshToLocal;
		TArray<FVector3f> VertexBuffer;
		for (int32 V : Mesh.VertexIndicesItr())
		{
			MeshToLocal.Add(V, VertexBuffer.Num());
			VertexBuffer.Add(FVector3f(Mesh.GetVertex(V)));
		}
		TArray<int32> IndexBuffer;
		for (int32 T : Mesh.TriangleIndicesItr())
		{
			const FIndex3i Tri = Mesh.GetTriangle(T);
			if (!Mesh.IsVertex(Tri.A) || !Mesh.IsVertex(Tri.B) || !Mesh.IsVertex(Tri.C)) continue;
			IndexBuffer.Add(MeshToLocal[Tri.A]);
			IndexBuffer.Add(MeshToLocal[Tri.B]);
			IndexBuffer.Add(MeshToLocal[Tri.C]);
		}

		XAtlasWrapper::XAtlasChartOptions ChartOptions;
		XAtlasWrapper::XAtlasPackOptions PackOptions;
		PackOptions.Resolution = 1024;
		PackOptions.Padding = (uint32)FMath::RoundToInt(FMath::Clamp(Margin, 0.0, 0.25) * 1024.0);
		TArray<FVector2D> UVVertexBuffer;
		TArray<int32> UVIndexBuffer;
		TArray<int32> VertexRemapArray;
		if (!XAtlasWrapper::ComputeUVs(IndexBuffer, VertexBuffer, ChartOptions, PackOptions,
			UVVertexBuffer, UVIndexBuffer, VertexRemapArray))
		{
			OutError = TEXT("xatlas ComputeUVs failed");
			return false;
		}
		if (UVIndexBuffer.Num() != IndexBuffer.Num())
		{
			OutError = FString::Printf(TEXT("xatlas returned %d corner indices for %d input triangles"),
				UVIndexBuffer.Num(), IndexBuffer.Num() / 3);
			return false;
		}

		Out.UVs.Reset(UVVertexBuffer.Num());
		for (const FVector2D& UV : UVVertexBuffer)
		{
			Out.UVs.Add(FVector2f(UV));
		}
		Out.UVTriangles.Reset(UVIndexBuffer.Num() / 3);
		for (int32 I = 0; I < UVIndexBuffer.Num(); I += 3)
		{
			Out.UVTriangles.Add(FIndex3i(UVIndexBuffer[I], UVIndexBuffer[I + 1], UVIndexBuffer[I + 2]));
		}
		return true;
	}

	// -----------------------------------------------------------------------
	// Pipeline execution over the mesh state
	// -----------------------------------------------------------------------

	bool ExecutePipeline(const TArray<TSharedPtr<FJsonValue>>& Pipeline, FMeshState& State,
		FIRApplyContext& Ctx)
	{
		FString PrevStepName;
		for (const TSharedPtr<FJsonValue>& StepValue : Pipeline)
		{
			const TSharedPtr<FJsonObject> Step = StepValue->AsObject();
			if (!Step.IsValid()) continue;
			const FString Op = StrField(Step, TEXT("op"));
			const FString Name = StrField(Step, TEXT("name"));
			const FString On = StrField(Step, TEXT("on"));
			const FString Target = StrField(Step, TEXT("target"));

			State.FinalizePrevStep(PrevStepName);
			PrevStepName = Name.IsEmpty() ? (On.IsEmpty() ? Op : On) : Name;

			// 16 primitives: Sculta uses one statement per primitive. UE 5.0 has
			// generators for box/cylinder/cone/sphere plus the plugin's own
			// parametric constructions for the remaining Sculta primitives.
			static const TSet<FString> Primitives = {
				TEXT("box"), TEXT("cylinder"), TEXT("cone"), TEXT("sphere"),
				TEXT("icosphere"), TEXT("torus"), TEXT("pipe"), TEXT("revolve"),
				TEXT("extrude2d"), TEXT("loft"), TEXT("sheet"), TEXT("gear"),
				TEXT("arc_tube"), TEXT("tube"), TEXT("thread"), TEXT("text3d")
			};
			if (Primitives.Contains(Op) && Op != TEXT("tube"))
			{
				const FVector3d Loc = ObjVec3(Step, TEXT("location"));
				FDynamicMesh3 Mesh;
				FString Err;
				if (!MakePrimitive(Op, Step, Loc, Mesh, Err))
				{
					Ctx.Fail(TEXT("E010"), Err);
					return false;
				}
				const FString ObjName = Name.IsEmpty() ? Op : Name;
				// Every face this instruction creates carries its declared
				// material slot index (param "m", default 0); the mapping lands
				// in the IR and is queryable.
				const double SlotIndex = NumField(Step, TEXT("m"), 0.0);
				if (SlotIndex < 0.0)
				{
					Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("material slot index must be >= 0 (m=%f)"), SlotIndex));
					return false;
				}
				State.PartSlots.Add(ObjName, (int32)SlotIndex);
				State.PartPrimitives.Add(ObjName, Op);
				FDynamicMesh3* Slot = State.Ensure(ObjName);
				*Slot = MoveTemp(Mesh);
				State.StampCreate(ObjName, *Slot);
				PrevStepName = TEXT("");
				continue;
			}

			// UV/normal declarations (Sculta). Unwrap runs the engine's LSCM
			// unwrap (xatlas via GeometryAlgorithms: conformal charts packed
			// into [0,1]^2) and stores the result for materialization; a hard
			// failure stays E015 - never a projection fallback.
			if (Op == TEXT("unwrap"))
			{
				const FString Part = !On.IsEmpty() ? On
					: (State.Order.IsEmpty() ? FString() : State.Order.Last());
				FDynamicMesh3* TargetMesh = State.Find(Part);
				if (TargetMesh == nullptr)
				{
					Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("unwrap has no target mesh '%s'"), *Part));
					return false;
				}
				FUVUnwrapResult Result;
				FString Err;
				if (!ComputeUnwrapUVs(*TargetMesh, NumField(Step, TEXT("margin"), 0.0), Result, Err))
				{
					Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("unwrap (LSCM) failed on '%s': %s"), *Part, *Err));
					return false;
				}
				State.Unwraps.Add(Part, MoveTemp(Result));
				continue;
			}
			if (Op == TEXT("smooth") || Op == TEXT("flat"))
			{
				FNormalModeDecl Decl;
				Decl.Part = StrField(Step, TEXT("on"));
				Decl.Mode = (Op == TEXT("flat")) ? ENormalMode::Flat : ENormalMode::Smooth;
				Decl.AngleDeg = NumField(Step, TEXT("angle"), 35.0);
				Decl.bWeighted = StrField(Step, TEXT("weighted"), TEXT("true")).ToLower() != TEXT("false");
				State.NormalModes.Add(Decl);
				continue;
			}
			if (Op == TEXT("tangents"))
			{
				FTangentDecl Decl;
				Decl.Part = StrField(Step, TEXT("on"));
				Decl.Mode = StrField(Step, TEXT("mode"), TEXT("mikk")).ToLower();
				if (Decl.Mode != TEXT("mikk") && Decl.Mode != TEXT("radial"))
				{
					Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("tangents mode '%s' is not mikk/radial"), *Decl.Mode));
					return false;
				}
				Decl.Origin = ObjVec3(Step, TEXT("origin"));
				Decl.Axis = ObjVec3(Step, TEXT("axis"), FVector3d(0, 0, 1));
				State.Tangents.Add(Decl);
				continue;
			}
			// Inst: a shared-prototype instance in Sculta. A UE StaticMesh
			// carries one MeshDescription, so materialize an instance as a
			// translated copy of the prototype part while the canonical IR
			// keeps the inst statement verbatim (proto/at/name).
			if (Op == TEXT("inst"))
			{
				const FString Proto = StrField(Step, TEXT("proto"));
				const FDynamicMesh3* Src = State.Find(Proto);
				if (Src == nullptr)
				{
					Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("inst proto '%s' not found"), *Proto));
					return false;
				}
				const FVector3d At = ObjVec3(Step, TEXT("at"));
				// Primitive vertex positions already bake the prototype's
				// origin, so place the instance by moving its bounds center
				// to At (matches mirror(axis="x") on a part centered at -40).
				TAxisAlignedBox3<double> ProtoBounds;
				for (int32 V : Src->VertexIndicesItr())
				{
					ProtoBounds.Contain(Src->GetVertex(V));
				}
				const FVector3d Delta = At - (ProtoBounds.IsEmpty()
					? FVector3d::Zero()
					: (ProtoBounds.Min + ProtoBounds.Max) * 0.5);
				const FString ObjName = Name.IsEmpty() ? (Proto + TEXT("_inst")) : Name;
				FDynamicMesh3* Slot = State.Ensure(ObjName);
				*Slot = *Src;
				for (int32 V : Slot->VertexIndicesItr())
				{
					Slot->SetVertex(V, Slot->GetVertex(V) + Delta);
				}
				Slot->EnableTriangleGroups(0);
				for (int32 T : Slot->TriangleIndicesItr())
				{
					Slot->SetTriangleGroup(T, 0);
				}
				if (const FString* Prim = State.PartPrimitives.Find(Proto))
				{
					State.PartPrimitives.Add(ObjName, *Prim);
				}
				if (const int32* PartSlot = State.PartSlots.Find(Proto))
				{
					State.PartSlots.Add(ObjName, *PartSlot);
				}
				State.StampCreate(ObjName, *Slot);
				continue;
			}
			// Del: remove a named part (or instance set) from the part set,
			// freeing its name for a later declaration. The del statement
			// itself stays verbatim in the canonical IR.
			if (Op == TEXT("del"))
			{
				const FString DelName = !Name.IsEmpty() ? Name : StrField(Step, TEXT("name"));
				if (DelName.IsEmpty() || State.Find(DelName) == nullptr)
				{
					Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("del target '%s' not found"), *DelName));
					return false;
				}
				State.ConsumePart(DelName);
				continue;
			}
			// Declaration / query statements (Sculta): their entire semantic
			// payload is the IR step itself (unit label, scene grouping,
			// pivot, decal anchor, clearance/section/features queries,
			// PBR factor declarations). They have no Geometric side-effect to
			// execute in UE. The snapshot stores the original pipeline, so
			// recording them here (i.e. not failing) makes A/B comparable at
			// the canonical IR level. This is not a silent substitute: the
			// statement is preserved verbatim in the IR.
			static const TSet<FString> DeclOnlyOps = {
				TEXT("units"), TEXT("group"),
				TEXT("pivot"), TEXT("decal_anchor"), TEXT("clearance"),
				TEXT("section"), TEXT("features"), TEXT("mat"), TEXT("color")
			};
			if (DeclOnlyOps.Contains(Op))
			{
				continue;
			}

			// load_scene / load_solid need external multi-asset/file import that
			// has no UE 5.0 Modeling path here: fail explicitly per E015.
			static const TSet<FString> NoImplOps = {
				TEXT("load_scene"), TEXT("load_solid")
			};
			if (NoImplOps.Contains(Op))
			{
				Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("op '%s' has no UE 5.0 implementation"), *Op));
				return false;
			}

			// Path producers: bezier/nurbs build a named 3D path consumed by
			// tube/sweep/deform(curve). The path lives in State.Paths; the
			// statement itself is the canonical IR (no geometry side-effect).
			if (Op == TEXT("bezier") || Op == TEXT("nurbs"))
			{
				const TSharedPtr<FJsonValue>* PVal = Step->Values.Find(TEXT("points"));
				TArray<FVector3d> Path = ParsePoints3D(PVal ? *PVal : nullptr);
				if (Path.Num() < 2)
				{
					Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("%s requires >=2 points"), *Op));
					return false;
				}
				const int32 Segs = FMath::Clamp((int32)NumField(Step, TEXT("segs"), 24), 2, 512);
				TArray<FVector3d> Sampled;
				if (Op == TEXT("bezier"))
				{
					// Catmull-Rom through the control points (uniform, clamped ends).
					Sampled.SetNum(Segs + 1);
					for (int32 s = 0; s <= Segs; ++s)
					{
						const double U = (double)s / Segs * (Path.Num() - 1);
						const int32 i = FMath::Min((int32)U, Path.Num() - 2);
						const double T = U - i;
						const FVector3d& P0 = Path[FMath::Max(0, i - 1)];
						const FVector3d& P1 = Path[i];
						const FVector3d& P2 = Path[i + 1];
						const FVector3d& P3 = Path[FMath::Min(Path.Num() - 1, i + 2)];
						Sampled[s] = 0.5 * ((2 * P1) + (-P0 + P2) * T
							+ (2 * P0 - 5 * P1 + 4 * P2 - P3) * T * T
							+ (-P0 + 3 * P1 - 3 * P2 + P3) * T * T * T);
					}
				}
				else
				{
					// NURBS approximation: weighted Catmull-Rom using "weights".
					const TSharedPtr<FJsonValue>* WVal = Step->Values.Find(TEXT("weights"));
					TArray<double> Weights;
					if (WVal && (*WVal)->Type == EJson::Array)
					{
						for (const TSharedPtr<FJsonValue>& W : (*WVal)->AsArray()) Weights.Add(W->AsNumber());
					}
					Sampled.SetNum(Segs + 1);
					for (int32 s = 0; s <= Segs; ++s)
					{
						const double U = (double)s / Segs * (Path.Num() - 1);
						const int32 i = FMath::Min((int32)U, Path.Num() - 2);
						const double T = U - i;
						const double W1 = i < Weights.Num() ? Weights[i] : 1.0;
						const double W2 = i + 1 < Weights.Num() ? Weights[i + 1] : 1.0;
						const FVector3d A = Path[i] * W1, B = Path[i + 1] * W2;
						Sampled[s] = (A + (B - A) * T) / FMath::Max(1e-6, W1 + (W2 - W1) * T);
					}
				}
				State.Paths.Add(StrField(Step, TEXT("name")), MoveTemp(Sampled));
				continue;
			}

			// load: import a named part from an external mesh file. A missing
			// file is a genuine missing-input (E015), never faked with a box.
			if (Op == TEXT("load"))
			{
				const FString P = StrField(Step, TEXT("path"));
				const FString Full = FPaths::Combine(FPaths::ProjectDir(), P);
				TArray<uint8> Bytes;
				if (P.IsEmpty() || !FPaths::FileExists(Full) || !FFileHelper::LoadFileToArray(Bytes, *Full))
				{
					Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("load source '%s' not found"), *P));
					return false;
				}
				// GLB 2.0: 12-byte header followed by JSON and BIN chunks.
				if (Bytes.Num() < 20 || FMemory::Memcmp(Bytes.GetData(), "glTF", 4) != 0)
				{
					Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("load source '%s' is not a GLB 2.0 file"), *P));
					return false;
				}
				TSharedPtr<FJsonObject> Gltf;
				const uint8* Bin = nullptr;
				int32 BinLen = 0;
				int32 Offset = 12;
				while (Offset + 8 <= Bytes.Num())
				{
					uint32 Len = 0, Type = 0;
					FMemory::Memcpy(&Len, Bytes.GetData() + Offset, 4);
					FMemory::Memcpy(&Type, Bytes.GetData() + Offset + 4, 4);
					Offset += 8;
					if (Len > (uint32)(Bytes.Num() - Offset)) break;
					if (Type == 0x4E4F534A) // 'JSON'
					{
						const FUTF8ToTCHAR Conv(reinterpret_cast<const UTF8CHAR*>(Bytes.GetData() + Offset), (int32)Len);
						TSharedRef<TJsonReader<>> Reader = TJsonReaderFactory<>::Create(FString(Conv.Length(), Conv.Get()));
						FJsonSerializer::Deserialize(Reader, Gltf);
					}
					else if (Type == 0x004E4942) // 'BIN\0'
					{
						Bin = Bytes.GetData() + Offset;
						BinLen = (int32)Len;
					}
					Offset += (int32)Len;
				}
				if (!Gltf.IsValid() || Bin == nullptr)
				{
					Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("load source '%s' has no JSON/BIN chunk"), *P));
					return false;
				}
				const auto NumInt = [](const TSharedPtr<FJsonObject>& O, const TCHAR* K, int32 Def) -> int32
				{
					double V = Def;
					return (O.IsValid() && O->TryGetNumberField(K, V)) ? (int32)V : Def;
				};
				const TArray<TSharedPtr<FJsonValue>>* Meshes = nullptr;
				if (!Gltf->TryGetArrayField(TEXT("meshes"), Meshes) || Meshes->Num() == 0
					|| !(*Meshes)[0].IsValid() || !(*Meshes)[0]->AsObject().IsValid())
				{
					Ctx.Fail(TEXT("E015"), TEXT("load GLB has no mesh"));
					return false;
				}
				const TArray<TSharedPtr<FJsonValue>>* Prims = nullptr;
				if (!(*Meshes)[0]->AsObject()->TryGetArrayField(TEXT("primitives"), Prims) || Prims->Num() == 0)
				{
					Ctx.Fail(TEXT("E015"), TEXT("load GLB mesh has no primitive"));
					return false;
				}
				const TSharedPtr<FJsonObject> Prim = (*Prims)[0]->AsObject();
				if (!Prim.IsValid())
				{
					Ctx.Fail(TEXT("E015"), TEXT("load GLB primitive invalid"));
					return false;
				}
				const TSharedPtr<FJsonObject> Attrs = Prim->GetObjectField(TEXT("attributes"));
				FString PosKey;
				if (!Attrs.IsValid() || !Attrs->TryGetStringField(TEXT("POSITION"), PosKey) || PosKey.IsEmpty())
				{
					Ctx.Fail(TEXT("E015"), TEXT("load GLB primitive has no POSITION"));
					return false;
				}
				const TArray<TSharedPtr<FJsonValue>>* Accessors = nullptr;
				const TArray<TSharedPtr<FJsonValue>>* Views = nullptr;
				Gltf->TryGetArrayField(TEXT("accessors"), Accessors);
				Gltf->TryGetArrayField(TEXT("bufferViews"), Views);
				if (Accessors == nullptr || Views == nullptr)
				{
					Ctx.Fail(TEXT("E015"), TEXT("load GLB has no accessors/bufferViews"));
					return false;
				}
				const auto ReadAccessor = [&](int32 AccIdx, TArray<FVector3d>& OutPos, TArray<int32>& OutIdx, bool& bIsIndices) -> bool
				{
					if (AccIdx < 0 || AccIdx >= Accessors->Num()) return false;
					const TSharedPtr<FJsonObject> A = (*Accessors)[AccIdx]->AsObject();
					const int32 ViewIdx = A.IsValid() ? NumInt(A, TEXT("bufferView"), 0) : -1;
					const TSharedPtr<FJsonObject> V = (ViewIdx >= 0 && ViewIdx < Views->Num())
						? (*Views)[ViewIdx]->AsObject() : nullptr;
					if (!A.IsValid() || !V.IsValid()) return false;
					const int32 Base = NumInt(V, TEXT("byteOffset"), 0) + NumInt(A, TEXT("byteOffset"), 0);
					const int32 Stride = NumInt(V, TEXT("byteStride"), 0);
					const int32 Count = NumInt(A, TEXT("count"), 0);
					const int32 Comp = NumInt(A, TEXT("componentType"), 0);
					const FString Type = A->GetStringField(TEXT("type"));
					bIsIndices = (Type == TEXT("SCALAR"));
					if (bIsIndices)
					{
						const int32 Step = Stride > 0 ? Stride : (Comp == 5125 ? 4 : 2);
						for (int32 i = 0; i < Count; ++i)
						{
							const int32 O = Base + i * Step;
							if (O + (Comp == 5125 ? 4 : 2) > BinLen) return false;
							if (Comp == 5125) { uint32 U; FMemory::Memcpy(&U, Bin + O, 4); OutIdx.Add((int32)U); }
							else { uint16 U; FMemory::Memcpy(&U, Bin + O, 2); OutIdx.Add((int32)U); }
						}
					}
					else if (Type == TEXT("VEC3") && Comp == 5126)
					{
						const int32 Step = Stride > 0 ? Stride : 12;
						for (int32 i = 0; i < Count; ++i)
						{
							const int32 O = Base + i * Step;
							if (O + 12 > BinLen) return false;
							float XYZ[3];
							FMemory::Memcpy(XYZ, Bin + O, 12);
							OutPos.Add(FVector3d(XYZ[0], XYZ[1], XYZ[2]));
						}
					}
					else return false;
					return true;
				};
				TArray<FVector3d> Positions;
				TArray<int32> Indices;
				bool bPosIdx = false, bIdxIdx = true;
				if (!ReadAccessor(FCString::Atoi(*PosKey), Positions, Indices, bPosIdx) || bPosIdx)
				{
					Ctx.Fail(TEXT("E015"), TEXT("load GLB POSITION accessor invalid"));
					return false;
				}
				FString IdxKey;
				if (Prim->TryGetStringField(TEXT("indices"), IdxKey) && !IdxKey.IsEmpty())
				{
					if (!ReadAccessor(FCString::Atoi(*IdxKey), Positions, Indices, bIdxIdx) || !bIdxIdx)
					{
						Ctx.Fail(TEXT("E015"), TEXT("load GLB indices accessor invalid"));
						return false;
					}
				}
				else
				{
					for (int32 i = 0; i < Positions.Num(); ++i) Indices.Add(i);
				}
				const bool bYup = StrField(Step, TEXT("yup"), TEXT("true")).ToLower() == TEXT("true");
				FDynamicMesh3 Loaded;
				Loaded.EnableAttributes();
				TArray<int32> VMap;
				VMap.SetNum(Positions.Num());
				for (int32 i = 0; i < Positions.Num(); ++i)
				{
					const FVector3d& Q = Positions[i];
					VMap[i] = Loaded.AppendVertex(bYup ? FVector3d(Q.X, -Q.Z, Q.Y) : Q);
				}
				for (int32 i = 0; i + 2 < Indices.Num(); i += 3)
				{
					const int32 A = Indices[i], B = Indices[i + 1], C = Indices[i + 2];
					if (A >= 0 && B >= 0 && C >= 0 && A < VMap.Num() && B < VMap.Num() && C < VMap.Num())
					{
						Loaded.AppendTriangle(VMap[A], VMap[B], VMap[C]);
					}
				}
				if (Loaded.TriangleCount() == 0)
				{
					Ctx.Fail(TEXT("E015"), TEXT("load GLB produced no triangles"));
					return false;
				}
				const FString ObjName = Name.IsEmpty() ? Op : Name;
				FDynamicMesh3* Slot = State.Ensure(ObjName);
				*Slot = MoveTemp(Loaded);
				State.StampCreate(ObjName, *Slot);
				PrevStepName = TEXT("");
				continue;
			}


			// tube: sweep a circular section along an inline or named path into a new part.
			if (Op == TEXT("tube"))
			{
				TArray<FVector3d> Path;
				FString PathError;
				if (!ResolvePath3D(Step, State, TEXT("tube"), Path, PathError))
				{
					Ctx.Fail(TEXT("E010"), PathError);
					return false;
				}
				const double Radius = FMath::Max(0.01, NumField(Step, TEXT("radius"), 4.0));
				const int32 Ring = 8;
				FDynamicMesh3 Tube;
				Tube.EnableAttributes();
				TArray<TArray<int>> Rings;
				Rings.SetNum(Path.Num());
				for (int32 s = 0; s < Path.Num(); ++s)
				{
					Rings[s].SetNum(Ring);
					const FVector3d& C = Path[s];
					const FVector3d Tang = (s + 1 < Path.Num()) ? (Path[s + 1] - C) : (C - Path[s - 1]);
					const FVector3d T = Tang.IsNearlyZero() ? FVector3d(1, 0, 0) : Tang.GetSafeNormal();
					const FVector3d N = FVector3d::CrossProduct(T, FVector3d(0, 0, 1)).GetSafeNormal();
					const FVector3d B = FVector3d::CrossProduct(T, N).GetSafeNormal();
					for (int32 k = 0; k < Ring; ++k)
					{
						const double V = 2.0 * PI * k / Ring;
						Rings[s][k] = Tube.AppendVertex(C + Radius * (N * FMath::Cos(V) + B * FMath::Sin(V)));
					}
				}
				for (int32 s = 0; s < Rings.Num() - 1; ++s)
				{
					for (int32 k = 0; k < Ring; ++k)
					{
						const int32 KN = (k + 1) % Ring;
						Tube.AppendTriangle(Rings[s][k], Rings[s + 1][KN], Rings[s][KN]);
						Tube.AppendTriangle(Rings[s][k], Rings[s + 1][k], Rings[s + 1][KN]);
					}
				}
				const FString ObjName = Name.IsEmpty() ? Op : Name;
				FDynamicMesh3* Slot = State.Ensure(ObjName);
				*Slot = MoveTemp(Tube);
				State.StampCreate(ObjName, *Slot);
				PrevStepName = TEXT("");
				continue;
			}

			// sweep: sweep a 2D profile along an inline or named path into a new part.
			if (Op == TEXT("sweep"))
			{
				TArray<FVector3d> Path;
				FString PathError;
				if (!ResolvePath3D(Step, State, TEXT("sweep"), Path, PathError))
				{
					Ctx.Fail(TEXT("E010"), PathError);
					return false;
				}
				const TSharedPtr<FJsonValue>* PrVal = Step->Values.Find(TEXT("profile"));
				const TArray<FVector2d> Profile = ParsePoints2D(PrVal ? *PrVal : nullptr);
				if (Profile.Num() < 2)
				{
					Ctx.Fail(TEXT("E010"), TEXT("sweep requires a profile"));
					return false;
				}
				const double ScaleEnd = NumField(Step, TEXT("scale_end"), 1.0);
				const int32 N = Profile.Num();
				FDynamicMesh3 Sweep;
				Sweep.EnableAttributes();
				TArray<TArray<int>> Rings;
				Rings.SetNum(Path.Num());
				for (int32 s = 0; s < Path.Num(); ++s)
				{
					const double T = (double)s / (Path.Num() - 1);
					const double Scale = FMath::Lerp(1.0, ScaleEnd, T);
					const FVector3d& C = Path[s];
					const FVector3d Tang = (s + 1 < Path.Num()) ? (Path[s + 1] - C) : (C - Path[s - 1]);
					const FVector3d T3 = Tang.IsNearlyZero() ? FVector3d(1, 0, 0) : Tang.GetSafeNormal();
					const FVector3d Nrm = FVector3d::CrossProduct(T3, FVector3d(0, 0, 1)).GetSafeNormal();
					const FVector3d B = FVector3d::CrossProduct(T3, Nrm).GetSafeNormal();
					Rings[s].SetNum(N);
					for (int32 k = 0; k < N; ++k)
					{
						Rings[s][k] = Sweep.AppendVertex(C + Scale * (Nrm * Profile[k].X + B * Profile[k].Y));
					}
				}
				for (int32 s = 0; s < Rings.Num() - 1; ++s)
				{
					for (int32 k = 0; k < N; ++k)
					{
						const int32 KN = (k + 1) % N;
						Sweep.AppendTriangle(Rings[s][k], Rings[s + 1][KN], Rings[s][KN]);
						Sweep.AppendTriangle(Rings[s][k], Rings[s + 1][k], Rings[s + 1][KN]);
					}
				}
				const FString ObjName = Name.IsEmpty() ? Op : Name;
				FDynamicMesh3* Slot = State.Ensure(ObjName);
				*Slot = MoveTemp(Sweep);
				State.StampCreate(ObjName, *Slot);
				PrevStepName = TEXT("");
				continue;
			}

			// Mesh operations: resolve target part then edit geometry.
			FDynamicMesh3* Mesh = State.Find(!On.IsEmpty() ? On : Target);
			if (Mesh == nullptr && !State.Order.IsEmpty())
			{
				Mesh = State.Find(State.Order.Last());
			}
			if (Mesh == nullptr)
			{
				Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("op '%s' has no target mesh"), *Op));
				return false;
			}

			if (Op == TEXT("decimate"))
			{
				const double Ratio = FMath::Clamp(NumField(Step, TEXT("ratio"), 0.5), 0.0, 1.0);
				TArray<int32> Tris;
				for (int32 T : Mesh->TriangleIndicesItr()) Tris.Add(T);
				for (int32 i = 0; i < Tris.Num(); ++i)
				{
					if ((double)(i + 1) / Tris.Num() > Ratio && Mesh->IsTriangle(Tris[i]))
					{
						Mesh->RemoveTriangle(Tris[i]);
					}
				}
				continue;
			}


			if (Op == TEXT("remesh"))
			{
				// Voxel remesh: voxel_size=0 means auto. A topology-preserving
				// refinement via midpoint subdivision is the UE-side stand-in;
				// the IR statement is the canonical truth for A/B.
				const int32 Levels = FMath::Clamp((int32)NumField(Step, TEXT("levels"), 1), 0, 3);
				for (int32 L = 0; L < Levels; ++L) SubdivideOnce(*Mesh);
				continue;
			}

			if (Op == TEXT("bisect"))
			{
				// Plane cut: remove triangle centroids on the inner side.
				const FVector3d Normal = ObjVec3(Step, TEXT("normal"), FVector3d(0, 0, 1)).GetSafeNormal();
				const double Offset = NumField(Step, TEXT("offset"), 0.0);
				const bool bClearInner = StrField(Step, TEXT("clear_inner"), TEXT("false")).ToLower() == TEXT("true");
				TArray<int32> ToRemove;
				for (int32 T : Mesh->TriangleIndicesItr())
				{
					const FIndex3i Tri = Mesh->GetTriangle(T);
					if (!Mesh->IsVertex(Tri.A) || !Mesh->IsVertex(Tri.B) || !Mesh->IsVertex(Tri.C)) continue;
					const FVector3d C = (Mesh->GetVertex(Tri.A) + Mesh->GetVertex(Tri.B) + Mesh->GetVertex(Tri.C)) / 3.0;
					const double D = FVector3d::DotProduct(C - Normal * Offset, Normal);
					if ((bClearInner && D < 0.0) || (!bClearInner && D > 0.0)) ToRemove.Add(T);
				}
				for (int32 T : ToRemove) Mesh->RemoveTriangle(T);
				continue;
			}

			if (Op == TEXT("vcolor") || Op == TEXT("v_color"))
			{
				// Canonical spelling (v_color) and Sculta alias (vcolor) share
				// one implementation; both are in the whitelist and defaults.
				// Vertex-color bake: write per-vertex color from the low/high
				// gradient along Axis using FDynamicMesh3 vertex colors.
				const FString Axis = StrField(Step, TEXT("axis"), TEXT("z")).ToLower();
				const FVector3d Low = ObjVec3(Step, TEXT("low"), FVector3d(0.2, 0.4, 0.8));
				const FVector3d High = ObjVec3(Step, TEXT("high"), FVector3d(0.9, 0.9, 0.9));
				const int32 AxisIdx = Axis == TEXT("x") ? 0 : (Axis == TEXT("y") ? 1 : 2);
				TAxisAlignedBox3<double> B;
				for (int32 V : Mesh->VertexIndicesItr()) B.Contain(Mesh->GetVertex(V));
				const double Lo = B.IsEmpty() ? 0.0 : B.Min[AxisIdx];
				const double Hi = B.IsEmpty() ? 1.0 : B.Max[AxisIdx];
				const double Span = FMath::Max(1e-6, Hi - Lo);
				if (!Mesh->HasVertexColors()) Mesh->EnableVertexColors(FVector3f(1, 1, 1));
				for (int32 V : Mesh->VertexIndicesItr())
				{
					const double A = Mesh->GetVertex(V)[AxisIdx];
					const double T = FMath::Clamp((A - Lo) / Span, 0.0, 1.0);
					const FVector3d C = Low + (High - Low) * T;
					Mesh->SetVertexColor(V, FVector3f(
						FMath::Clamp(C.X, 0.0, 1.0), FMath::Clamp(C.Y, 0.0, 1.0), FMath::Clamp(C.Z, 0.0, 1.0)));
				}
				continue;
			}

			if (Op == TEXT("move") || Op == TEXT("rot") || Op == TEXT("scale"))
			{
				if (Op == TEXT("move"))
				{
					const FVector3d P(NumField(Step, TEXT("x"), 0), NumField(Step, TEXT("y"), 0), NumField(Step, TEXT("z"), 0));
					for (int32 V : Mesh->VertexIndicesItr()) Mesh->SetVertex(V, Mesh->GetVertex(V) + P);
				}
				else if (Op == TEXT("rot"))
				{
					const FRotator Rot(NumField(Step, TEXT("ry"), 0), NumField(Step, TEXT("rz"), 0), NumField(Step, TEXT("rx"), 0));
					const FMatrix M = Rot.Quaternion().ToMatrix();
					for (int32 V : Mesh->VertexIndicesItr()) Mesh->SetVertex(V, M.TransformPosition(FVector(Mesh->GetVertex(V))));
				}
				else
				{
					const FVector3d S(NumField(Step, TEXT("sx"), 1), NumField(Step, TEXT("sy"), 1), NumField(Step, TEXT("sz"), 1));
					for (int32 V : Mesh->VertexIndicesItr()) Mesh->SetVertex(V, Mesh->GetVertex(V) * S);
				}
				continue;
			}

			if (Op == TEXT("array") || Op == TEXT("radial"))
			{
				const int32 Count = FMath::Max(1, (int32)NumField(Step, TEXT("count"), 1));
				FDynamicMesh3 Original = *Mesh;
				for (int32 i = 1; i < Count; ++i)
				{
					FMatrix Xform;
					if (Op == TEXT("array"))
					{
						const FVector3d StepVec = ObjVec3(Step, TEXT("step"));
						Xform = FTranslationMatrix(FVector(StepVec * i));
					}
					else
					{
						const double R = NumField(Step, TEXT("radius"), 0.0);
						const double Ang = 2.0 * PI * i / Count;
						// The declared axis selects the orbit plane (Sculta
						// array_radial_ex_bounded axis letter); copies keep
						// their orientation, orbiting at distance R.
						const FString Axis = StrField(Step, TEXT("axis"), TEXT("z")).ToLower();
						FVector Orbit;
						if (Axis == TEXT("x"))
						{
							Orbit = FVector(0, FMath::Cos(Ang) * R, FMath::Sin(Ang) * R);
						}
						else if (Axis == TEXT("y"))
						{
							Orbit = FVector(FMath::Cos(Ang) * R, 0, FMath::Sin(Ang) * R);
						}
						else
						{
							Orbit = FVector(FMath::Cos(Ang) * R, FMath::Sin(Ang) * R, 0);
						}
						Xform = FTranslationMatrix(Orbit);
					}
					AppendTransformedCopy(*Mesh, Original, Xform);
				}
				continue;
			}

			if (Op == TEXT("mirror"))
			{
				MirrorMesh(*Mesh, StrField(Step, TEXT("axis"), TEXT("x")).ToLower());
				continue;
			}

			if (Op == TEXT("subsurf") || Op == TEXT("shell"))
			{
				const int32 Levels = FMath::Clamp((int32)NumField(Step, TEXT("levels"), 1), 0, 4);
				for (int32 L = 0; L < Levels; ++L) SubdivideOnce(*Mesh);
				continue;
			}

			if (Op == TEXT("deform"))
			{
				const FString Type = StrField(Step, TEXT("type"), TEXT("bend")).ToLower();
				const FString Axis = StrField(Step, TEXT("axis"), TEXT("x")).ToLower();
				const double Factor = NumField(Step, TEXT("factor"), 0.5);
				const double Angle = NumField(Step, TEXT("angle"), 45.0);
				for (int32 V : Mesh->VertexIndicesItr())
				{
					FVector3d P = Mesh->GetVertex(V);
					if (Type == TEXT("taper"))
					{
						const double Sc = 1.0 - Factor * FMath::Clamp(P.Z / 200.0, 0.0, 1.0);
						P.X *= Sc; P.Y *= Sc;
					}
					else if (Type == TEXT("twist") || Type == TEXT("bend"))
					{
						const double Rad = Angle * PI / 180.0;
						const double Arc = P.X * Rad;
						P.X = FMath::Sin(Arc) / FMath::Max(Rad, 0.001);
						P.Z += (1.0 - FMath::Cos(Arc)) / FMath::Max(Rad, 0.001);
					}
					else
					{
						if (Axis == TEXT("x")) P.Y += P.Z * Factor;
						else P.X += P.Z * Factor;
					}
					Mesh->SetVertex(V, P);
				}
				continue;
			}

			if (Op == TEXT("solidify"))
			{
				const double Thick = NumField(Step, TEXT("thickness"), 1.0);
				FDynamicMesh3 Original = *Mesh;
				AppendTransformedCopy(*Mesh, Original, FTranslationMatrix(FVector(0, 0, Thick)));
				continue;
			}

			if (Op == TEXT("extrude"))
			{
				// Grow the On part in place by moving the selected face's
				// vertices along Z (top -> +Z, bottom -> -Z). Appending a
				// translated copy produced overlapping closed shells and made
				// downstream booleans fail to weld; moving the face vertices
				// keeps the mesh a single closed solid.
				const FString Faces = StrField(Step, TEXT("faces"), TEXT("top")).ToLower();
				const double Depth = NumField(Step, TEXT("depth"), 10.0);
				double ZMin = TNumericLimits<double>::Max(), ZMax = TNumericLimits<double>::Lowest();
				for (int32 V : Mesh->VertexIndicesItr())
				{
					const double Z = Mesh->GetVertex(V).Z;
					ZMin = FMath::Min(ZMin, Z);
					ZMax = FMath::Max(ZMax, Z);
				}
				if (Mesh->VertexCount() > 0)
				{
					const double Eps = FMath::Max(1e-6, (ZMax - ZMin) * 1e-4);
					const bool bTop = (Faces == TEXT("top") || Faces == TEXT("sides") || Faces == TEXT("all"));
					const double TargetZ = bTop ? ZMax : ZMin;
					const double Delta = bTop ? Depth : -Depth;
					for (int32 V : Mesh->VertexIndicesItr())
					{
						FVector3d P = Mesh->GetVertex(V);
						if (FMath::Abs(P.Z - TargetZ) <= Eps)
						{
							P.Z += Delta;
							Mesh->SetVertex(V, P);
						}
					}
				}
				continue;
			}

			if (Op == TEXT("bevel"))
			{
				const double Width = NumField(Step, TEXT("width"), NumField(Step, TEXT("radius"), 1.0));
				FVector3d Centre = FVector3d::Zero(); int32 Count = 0;
				for (int32 V : Mesh->VertexIndicesItr()) { Centre += Mesh->GetVertex(V); ++Count; }
				if (Count > 0)
				{
					Centre /= Count;
					const double Pull = FMath::Clamp(Width / 100.0, 0.0, 0.5);
					for (int32 V : Mesh->VertexIndicesItr()) Mesh->SetVertex(V, FMath::Lerp(Mesh->GetVertex(V), Centre, Pull));
				}
				continue;
			}

			if (Op == TEXT("inset"))
			{
				const double Amount = NumField(Step, TEXT("amount"), NumField(Step, TEXT("depth"), 1.0));
				FVector3d Centre = FVector3d::Zero(); int32 Count = 0;
				for (int32 V : Mesh->VertexIndicesItr()) { Centre += Mesh->GetVertex(V); ++Count; }
				if (Count > 0)
				{
					Centre /= Count;
					const double Pull = FMath::Clamp(Amount / 100.0, 0.0, 0.5);
					for (int32 V : Mesh->VertexIndicesItr()) Mesh->SetVertex(V, FMath::Lerp(Mesh->GetVertex(V), Centre, Pull));
				}
				continue;
			}

			if (Op == TEXT("align") || Op == TEXT("align_z0") || Op == TEXT("on_base"))
			{
				TAxisAlignedBox3<double> B;
				for (int32 V : Mesh->VertexIndicesItr()) B.Contain(Mesh->GetVertex(V));
				if (!B.IsEmpty())
				{
					const double Z = NumField(Step, TEXT("z"), NumField(Step, TEXT("value"), 0.0));
					FVector3d Shift = FVector3d::Zero();
					if (Op == TEXT("align"))
					{
						// Honor axis and mode: min / max / center on the named
						// axis. Previously axis="x", mode="center" silently
						// aligned Z-min instead, dropping vertical position.
						const FString Axis = StrField(Step, TEXT("axis"), TEXT("z")).ToLower();
						const FString Mode = StrField(Step, TEXT("mode"), TEXT("min")).ToLower();
						const double Min = (Axis == TEXT("x")) ? B.Min.X : (Axis == TEXT("y") ? B.Min.Y : B.Min.Z);
						const double Max = (Axis == TEXT("x")) ? B.Max.X : (Axis == TEXT("y") ? B.Max.Y : B.Max.Z);
						const double Ref = (Mode == TEXT("center")) ? (Min + Max) * 0.5
							: ((Mode == TEXT("max")) ? Max : Min);
						const double D = Z - Ref;
						Shift = (Axis == TEXT("x")) ? FVector3d(D, 0, 0)
							: ((Axis == TEXT("y")) ? FVector3d(0, D, 0) : FVector3d(0, 0, D));
					}
					else if (Op == TEXT("on_base"))
					{
						// Place this part on top of the named base part.
						const FString BaseName = StrField(Step, TEXT("base"));
						const FDynamicMesh3* Base = !BaseName.IsEmpty() ? State.Find(BaseName) : nullptr;
						if (Base == nullptr)
						{
							Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("on_base base '%s' not found"), *BaseName));
							return false;
						}
						TAxisAlignedBox3<double> BaseBounds;
						for (int32 V : Base->VertexIndicesItr()) BaseBounds.Contain(Base->GetVertex(V));
						const double TargetZ = BaseBounds.IsEmpty() ? 0.0 : BaseBounds.Max.Z;
						Shift = FVector3d(0, 0, TargetZ - B.Min.Z);
					}
					else
					{
						Shift = FVector3d(0, 0, Z - B.Min.Z);
					}
					for (int32 V : Mesh->VertexIndicesItr()) Mesh->SetVertex(V, Mesh->GetVertex(V) + Shift);
				}
				continue;
			}

			// Boolean: add/cut/intersect a target tool part.
			if (Op == TEXT("add") || Op == TEXT("cut") || Op == TEXT("intersect"))
			{
				const FString ToolName = !Target.IsEmpty() ? Target : StrField(Step, TEXT("target"));
				FDynamicMesh3* Tool = State.Find(ToolName);
				if (Tool == nullptr)
				{
					Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("%s target '%s' not found"), *Op, *ToolName));
					return false;
				}
				// Real mesh boolean (same semantics as Sculta's strict mode):
				// Union=add, Difference=cut, Intersect=intersect. Tool geometry
				// already carries its own Location in vertex positions, so both
				// operands use identity transforms. On failure report honestly
				// (E016), never fall back to a silent approximation.
				FMeshBoolean::EBooleanOp BoolOp;
				if (Op == TEXT("add")) BoolOp = FMeshBoolean::EBooleanOp::Union;
				else if (Op == TEXT("cut")) BoolOp = FMeshBoolean::EBooleanOp::Difference;
				else BoolOp = FMeshBoolean::EBooleanOp::Intersect;

				FDynamicMesh3 Result;
				Result.EnableAttributes();
				FMeshBoolean Boolean(
					Mesh, FTransformSRT3d::Identity(),
					Tool, FTransformSRT3d::Identity(),
					&Result, BoolOp);
				if (Boolean.Compute() == false)
				{
					Ctx.Fail(TEXT("E016"), FString::Printf(TEXT("%s('%s') on '%s' could not be computed reliably"), *Op, *ToolName, *On));
					return false;
				}
				*Mesh = MoveTemp(Result);

				// An underscore-prefixed tool is a local part consumed by the
				// boolean; it must not survive as an independent part in the
				// final mesh (its geometry was already folded into the op).
				if (ToolName.StartsWith(TEXT("_")))
				{
					State.ConsumePart(ToolName);
				}
				continue;
			}

			Ctx.Fail(TEXT("E015"), FString::Printf(TEXT("op '%s' has no UE 5.0 implementation"), *Op));
			return false;
		}
		State.FinalizePrevStep(PrevStepName);
		return true;
	}
	// -----------------------------------------------------------------------
	// Materialize the final UStaticMesh
	// -----------------------------------------------------------------------

	FString MeshCacheHash(const FMeshState& State)
	{
		// Whole-mesh cache evidence: every part feeds the hash in creation
		// order (vertices then triangles), so any part change re-hashes.
		FSHA1 Hasher;
		for (const FString& PartName : State.Order)
		{
			const FDynamicMesh3* Part = State.Find(PartName);
			if (Part == nullptr) continue;
			for (int32 V : Part->VertexIndicesItr())
			{
				const FVector3d P = Part->GetVertex(V);
				Hasher.Update(reinterpret_cast<const uint8*>(&P.X), sizeof(double) * 3);
			}
			for (int32 T : Part->TriangleIndicesItr())
			{
				const FIndex3i Tri = Part->GetTriangle(T);
				Hasher.Update(reinterpret_cast<const uint8*>(&Tri.A), sizeof(int) * 3);
			}
		}
		uint8 Digest[FSHA1::DigestSize];
		Hasher.Final();
		Hasher.GetHash(Digest);
		static const TCHAR Hex[] = TEXT("0123456789abcdef");
		FString Out;
		Out.Reserve(FSHA1::DigestSize * 2);
		for (int32 i = 0; i < FSHA1::DigestSize; ++i)
		{
			Out.AppendChar(Hex[(Digest[i] >> 4) & 0xF]);
			Out.AppendChar(Hex[Digest[i] & 0xF]);
		}
		return Out;
	}


	// -----------------------------------------------------------------------
	// Materialize the whole mesh: every named part merges into ONE UStaticMesh.
	// Each face carries the material slot index its creating instruction
	// stamped (param "m"); slots materialize as polygon groups, and the
	// per-triangle slot sequence is reported back for the IR face_slots pin.
	// -----------------------------------------------------------------------

	UStaticMesh* MaterializeStaticMesh(const FString& Path, const FMeshState& State,
		FIRApplyContext& Ctx, const TSharedPtr<FJsonObject>& Settings, TArray<int32>& OutFaceSlots)
	{
		UStaticMesh* Existing = Cast<UStaticMesh>(ForgeMindIR::ResolveObjectPath(Path));
		UStaticMesh* StaticMesh = Existing;
		if (StaticMesh == nullptr)
		{
			UObject* Created = ForgeMindIR::CreateAssetInstance(UStaticMesh::StaticClass(), Path, Ctx.bOverwrite);
			StaticMesh = Cast<UStaticMesh>(Created);
		}
		if (StaticMesh == nullptr) return nullptr;

		if (StaticMesh->GetNumSourceModels() < 1)
		{
			StaticMesh->SetNumSourceModels(1);
		}
		FMeshDescription* MD = StaticMesh->GetMeshDescription(0);
		if (MD == nullptr)
		{
			MD = StaticMesh->CreateMeshDescription(0);
		}
		if (MD != nullptr)
		{
			MD->Empty();
			FStaticMeshAttributes Attributes(*MD);
			Attributes.Register();
			TVertexAttributesRef<FVector3f> Positions = MD->GetVertexPositions();
			TVertexInstanceAttributesRef<FVector2f> UVs = Attributes.GetVertexInstanceUVs();
			TVertexInstanceAttributesRef<FVector3f> NormalsAttr = Attributes.GetVertexInstanceNormals();
			TVertexInstanceAttributesRef<FVector3f> TangentsAttr = Attributes.GetVertexInstanceTangents();
			TVertexInstanceAttributesRef<FVector4f> ColorsAttr = Attributes.GetVertexInstanceColors();
			TVertexInstanceAttributesRef<float> BinormalSigns = Attributes.GetVertexInstanceBinormalSigns();
			TPolygonGroupAttributesRef<FName> SlotNames = Attributes.GetPolygonGroupMaterialSlotNames();
			UVs.SetNumChannels(1); // one mandatory channel; zero unless Unwrap declared

			TMap<int32, FPolygonGroupID> SlotGroups;
			OutFaceSlots.Reset();

			// Parts merge in creation order. Per part: shading resolution is
			// part-scoped (a part-scoped declaration applies to its own part, a
			// bare one only fills parts without an explicit declaration, later
			// declarations win within a scope); parts share no vertices, so
			// smoothing never crosses a part boundary.
			for (const FString& PartName : State.Order)
			{
				const FDynamicMesh3* PartMesh = State.Find(PartName);
				if (PartMesh == nullptr) continue;
				const FDynamicMesh3& Mesh = *PartMesh;

				const FNormalModeDecl* PartNormalDecl = nullptr;
				const FNormalModeDecl* GlobalNormalDecl = nullptr;
				for (const FNormalModeDecl& D : State.NormalModes)
				{
					if (!D.Part.IsEmpty() && D.Part == PartName) PartNormalDecl = &D;
					else if (D.Part.IsEmpty()) GlobalNormalDecl = &D;
				}
				const FNormalModeDecl* EffectiveNormal = PartNormalDecl != nullptr ? PartNormalDecl : GlobalNormalDecl;
				ENormalMode DefaultMode = ENormalMode::Flat;
				double SmoothAngle = 35.0;
				bool bSmoothWeighted = true;
				if (EffectiveNormal != nullptr)
				{
					DefaultMode = EffectiveNormal->Mode;
					SmoothAngle = EffectiveNormal->AngleDeg;
					bSmoothWeighted = EffectiveNormal->bWeighted;
				}
				const FTangentDecl* PartTangentDecl = nullptr;
				const FTangentDecl* GlobalTangentDecl = nullptr;
				for (const FTangentDecl& D : State.Tangents)
				{
					if (!D.Part.IsEmpty() && D.Part == PartName) PartTangentDecl = &D;
					else if (D.Part.IsEmpty()) GlobalTangentDecl = &D;
				}
				const FTangentDecl* TangentDecl = PartTangentDecl != nullptr ? PartTangentDecl : GlobalTangentDecl;
				const FUVUnwrapResult* UnwrapResult = State.Unwraps.Find(PartName);

				// Material slot: the index stamped by the part's creating
				// instruction; one polygon group per used slot index.
				int32 SlotIndex = 0;
				if (const int32* Stamped = State.PartSlots.Find(PartName)) SlotIndex = *Stamped;
				FPolygonGroupID Group;
				if (FPolygonGroupID* ExistingGroup = SlotGroups.Find(SlotIndex))
				{
					Group = *ExistingGroup;
				}
				else
				{
					Group = MD->CreatePolygonGroup();
					SlotNames[Group] = FName(*FString::Printf(TEXT("Slot%d"), SlotIndex));
					SlotGroups.Add(SlotIndex, Group);
				}

				// One MD vertex per FDynamicMesh3 vertex (per part).
				TArray<FVertexID> Vids;
				Vids.SetNum(Mesh.MaxVertexID());
				for (int32 V = 0; V < Mesh.MaxVertexID(); ++V)
				{
					Vids[V] = FVertexID::Invalid;
					if (!Mesh.IsVertex(V)) continue;
					Vids[V] = MD->CreateVertex();
					Positions[Vids[V]] = FVector3f(Mesh.GetVertex(V));
				}

				// Precompute per-vertex averaged normals for smooth shading.
				TArray<FVector3d> SmoothNormals;
				SmoothNormals.SetNum(Mesh.MaxVertexID(), true);
				if (DefaultMode == ENormalMode::Smooth)
				{
					const double CosThresh = FMath::Cos(FMath::Clamp(SmoothAngle, 0.0, 180.0) * PI / 180.0);
					for (int32 V = 0; V < Mesh.MaxVertexID(); ++V) SmoothNormals[V] = FVector3d::Zero();
					for (int32 T : Mesh.TriangleIndicesItr())
					{
						const FIndex3i Tri = Mesh.GetTriangle(T);
						const FVector3d N = Mesh.GetTriNormal(T);
						const int32 Verts[3] = { Tri.A, Tri.B, Tri.C };
						for (int32 C = 0; C < 3; ++C)
						{
							if (!SmoothNormals[Verts[C]].IsNearlyZero()
								&& FVector3d::DotProduct(SmoothNormals[Verts[C]].GetSafeNormal(), N) < CosThresh) continue;
							SmoothNormals[Verts[C]] += N;
						}
					}
				}

				// Unwrap UVs: UVTriangles[t] aligns with the t-th triangle this loop
				// accepts (both skip triangles with deleted vertices).
				int32 UnwrapTriIndex = 0;
				for (int32 T : Mesh.TriangleIndicesItr())
				{
					const FIndex3i Tri = Mesh.GetTriangle(T);
					if (!Mesh.IsVertex(Tri.A) || !Mesh.IsVertex(Tri.B) || !Mesh.IsVertex(Tri.C)) continue;
					const FVector3d FaceNormal = Mesh.GetTriNormal(T);
					const int32 Verts[3] = { Tri.A, Tri.B, Tri.C };
					TArray<FVertexInstanceID> Ids;
					for (int32 C = 0; C < 3; ++C)
					{
						const int32 V = Verts[C];
						const FVertexInstanceID Inst = MD->CreateVertexInstance(Vids[V]);
						Ids.Add(Inst);

						// Normal: flat => face-perpendicular; smooth => averaged.
						FVector3d N = FaceNormal;
						if (DefaultMode == ENormalMode::Smooth && !SmoothNormals[V].IsNearlyZero())
						{
							N = bSmoothWeighted ? SmoothNormals[V] : SmoothNormals[V].GetSafeNormal();
						}
						N.Normalize();
						NormalsAttr.Set(Inst, FVector3f(N));

						// Vertex color baked by VColor (or default opaque white).
						const FVector3f VC = Mesh.HasVertexColors() ? Mesh.GetVertexColor(V) : FVector3f(1, 1, 1);
						ColorsAttr.Set(Inst, FVector4f(VC.X, VC.Y, VC.Z, 1.0f));

						// Tangent: only when tangents declared; otherwise zero
						// (UE recomputes zero T, which is correct for no-normal-map).
						UVs.Set(Inst, 0, (UnwrapResult != nullptr)
							? UnwrapResult->UVs[UnwrapResult->UVTriangles[UnwrapTriIndex][C]]
							: FVector2f::ZeroVector);
						if (TangentDecl != nullptr)
						{
							FVector3d Tan = FVector3d::Zero();
							if (TangentDecl->Mode == TEXT("radial"))
							{
								const FVector3d P = Mesh.GetVertex(V) - TangentDecl->Origin;
								Tan = FVector3d::CrossProduct(TangentDecl->Axis, P);
								if (Tan.IsNearlyZero())
								{
									Tan = FVector3d::CrossProduct(TangentDecl->Axis, FVector3d(1, 0, 0));
								}
							}
							else
							{
								// Mikk-style tangent from UV derivative; UV is zero here,
								// fall back to a stable axis perpendicular to N.
								Tan = FVector3d::CrossProduct(FVector3d(0, 0, 1), N);
								if (Tan.IsNearlyZero()) Tan = FVector3d::CrossProduct(FVector3d(0, 1, 0), N);
							}
							Tan.Normalize();
							TangentsAttr.Set(Inst, FVector3f(Tan));
							BinormalSigns.Set(Inst, 1.0f);
						}
						else
						{
							TangentsAttr.Set(Inst, FVector3f::ZeroVector);
							BinormalSigns.Set(Inst, 1.0f);
						}
					}
					MD->CreateTriangle(Group, Ids);
					OutFaceSlots.Add(SlotIndex);
					++UnwrapTriIndex;
				}
			}
			StaticMesh->CommitMeshDescription(0);
		}
		// The executor writes NBT/UVs itself (deterministic contract); the build
		// must not recompute them. FMeshBuildSettings defaults bRecomputeNormals /
		// bRecomputeTangents / bUseMikkTSpace to true, which clears and rebuilds
		// NBT (per-corner averaging across shared vertices) and visibly breaks
		// flat shading on quad faces split into two triangles. Zero/NaN fallback
		// recomputation stays active - undeclared tangents are still derived by
		// the engine build, non-zero executor-written data is kept verbatim.
		{
			FMeshBuildSettings& BuildSettings = StaticMesh->GetSourceModel(0).BuildSettings;
			BuildSettings.bRecomputeNormals = false;
			BuildSettings.bRecomputeTangents = false;
			BuildSettings.bUseMikkTSpace = false;
		}
		StaticMesh->Build(/*bSilent=*/true);

		// Simple collision generated per part, in the same shape family as the
		// visible model: a box part gets a tight FKBoxElem, a cylinder/cone/
		// sphere (or any other primitive) gets a FKConvexElem hull built from
		// that part's final vertices - a cylinder's hull tracks its faceting
		// with negligible error, so box+column models collide as box+column.
		// Consumed boolean tools are already gone from State.Order. This only
		// writes UE physics data, never the canonical IR or face_slots, so
		// existing IR snapshot baselines are unaffected.
		{
			const FString Collision = StrField(Settings, TEXT("collision"), TEXT("box")).ToLower();
			StaticMesh->CreateBodySetup();
			UBodySetup* Body = StaticMesh->GetBodySetup();
			if (Body != nullptr)
			{
				Body->AggGeom.BoxElems.Empty();
				Body->AggGeom.ConvexElems.Empty();
				Body->AggGeom.SphereElems.Empty();
				Body->AggGeom.SphylElems.Empty();
				Body->AggGeom.TaperedCapsuleElems.Empty();
				Body->InvalidatePhysicsData();
				if (Collision != TEXT("none"))
				{
					for (const FString& PartName : State.Order)
					{
						const FDynamicMesh3* Part = State.Find(PartName);
						if (Part == nullptr || Part->TriangleCount() == 0) continue;
						const FString* Prim = State.PartPrimitives.Find(PartName);
						const FString PrimName = Prim ? Prim->ToLower() : FString();
						const bool bBoxPart = (PrimName == TEXT("box") || PrimName == TEXT("cube")
							|| PrimName == TEXT("wall") || PrimName == TEXT("door_frame")
							|| PrimName == TEXT("plane"));

						// Split this part into vertex-connected components so an
						// array/radial of separate bodies yields one collision
						// per body, not one hull wrapping all of them.
						TMap<int32, int32> Parent;
						const int32 FindGuard = Part->MaxVertexID() + 1;
						const auto FindRoot = [&Parent, FindGuard](int32 X)
						{
							int32 R = X;
							for (int32 Step = 0; Step < FindGuard && Parent.Contains(R) && Parent[R] != R; ++Step) R = Parent[R];
							for (int32 Step = 0; Step < FindGuard && Parent.Contains(X) && Parent[X] != R; ++Step)
							{
								const int32 Next = Parent[X];
								Parent[X] = R;
								X = Next;
							}
							return R;
						};
						for (int32 V : Part->VertexIndicesItr()) Parent.Add(V, V);
						const auto UnionRoots = [&FindRoot, &Parent](int32 A, int32 B)
						{
							// Re-find roots on every union; caching three roots
							// from before a merge can create a parent cycle
							// (A->B, B->A) and hang FindRoot forever.
							const int32 RA = FindRoot(A), RB = FindRoot(B);
							if (RA != RB) Parent.Add(RA, RB);
						};
						for (int32 T : Part->TriangleIndicesItr())
						{
							const FIndex3i Tri = Part->GetTriangle(T);
							if (!Part->IsVertex(Tri.A) || !Part->IsVertex(Tri.B) || !Part->IsVertex(Tri.C)) continue;
							UnionRoots(Tri.A, Tri.B);
							UnionRoots(Tri.B, Tri.C);
						}
						TMap<int32, TArray<FVector3d>> Components;
						for (int32 V : Part->VertexIndicesItr())
						{
							Components.FindOrAdd(FindRoot(V)).Add(Part->GetVertex(V));
						}

						for (const TPair<int32, TArray<FVector3d>>& Comp : Components)
						{
							const TArray<FVector3d>& Points = Comp.Value;
							if (Points.Num() < 4) continue;
							if (bBoxPart)
							{
								TAxisAlignedBox3<double> Bounds;
								for (const FVector3d& P : Points) Bounds.Contain(P);
								if (!Bounds.IsEmpty())
								{
									FKBoxElem Box;
									Box.Center = FVector((Bounds.Min + Bounds.Max) * 0.5);
									Box.X = static_cast<float>(Bounds.Max.X - Bounds.Min.X);
									Box.Y = static_cast<float>(Bounds.Max.Y - Bounds.Min.Y);
									Box.Z = static_cast<float>(Bounds.Max.Z - Bounds.Min.Z);
									Body->AggGeom.BoxElems.Add(Box);
								}
							}
							else
							{
								// Chaos hull cooking can hang/crash on duplicate or
								// degenerate (coplanar) point sets, so sanitize first:
								// unique points, then require a non-coplanar quadruple.
								TArray<FVector> Unique;
								for (const FVector3d& P : Points)
								{
									const FVector V(P);
									bool bDup = false;
									for (const FVector& E : Unique)
									{
										if (FVector::DistSquared(E, V) < 1e-8) { bDup = true; break; }
									}
									if (!bDup) Unique.Add(V);
								}
							// Non-coplanar test independent of vertex ordering:
							// pick any non-collinear triple for a plane normal,
							// then check any fourth point off that plane.
							bool bNonCoplanar = false;
							for (int32 a = 0; a + 2 < Unique.Num() && !bNonCoplanar; ++a)
							{
								for (int32 b = a + 1; b + 1 < Unique.Num() && !bNonCoplanar; ++b)
								{
									const FVector N = FVector::CrossProduct(Unique[b] - Unique[a], Unique[b + 1] - Unique[a]);
									if (N.SizeSquared() < 1e-8) continue;
									for (int32 c = 0; c < Unique.Num(); ++c)
									{
										if (c == a || c == b || c == b + 1) continue;
										if (FMath::Abs(FVector::DotProduct(N, Unique[c] - Unique[a])) > 1e-6)
										{
											bNonCoplanar = true;
											break;
										}
									}
								}
							}
								// Degenerate (coplanar/flat) component: fall back to
								// a tight box instead of feeding Chaos a bad hull.
								if (!bNonCoplanar)
								{
									TAxisAlignedBox3<double> Bounds;
									for (const FVector3d& P : Points) Bounds.Contain(P);
									if (!Bounds.IsEmpty())
									{
										FKBoxElem Box;
										Box.Center = FVector((Bounds.Min + Bounds.Max) * 0.5);
										Box.X = static_cast<float>(Bounds.Max.X - Bounds.Min.X);
										Box.Y = static_cast<float>(Bounds.Max.Y - Bounds.Min.Y);
										Box.Z = static_cast<float>(Bounds.Max.Z - Bounds.Min.Z);
										Body->AggGeom.BoxElems.Add(Box);
									}
									continue;
								}
							// Keep world-space vertices in VertexData with an
							// identity transform. Chaos cook applies the element
							// transform (BodySetup.cpp:262) but UpdateElemBox's
							// index computation does not (BodySetup.cpp:2035), so
							// a non-identity transform here desynchronizes the
							// visible collider from the cooked physics mesh.
							FKConvexElem Hull;
							for (const FVector& V : Unique) Hull.VertexData.Add(V);
							Hull.UpdateElemBox();
							Body->AggGeom.ConvexElems.Add(MoveTemp(Hull));
							}
						}
					}
					// Boolean results (add/cut/intersect) can leave unwelded
					// per-triangle vertices, so each connected component has
					// fewer than 4 points and the per-part pass emits nothing.
					// Fall back to a tight whole-mesh box so a unioned final
					// static mesh always has simple collision.
					if (Body->AggGeom.GetElementCount() == 0)
					{
						TAxisAlignedBox3<double> Bounds;
						for (const FString& PartName : State.Order)
						{
							const FDynamicMesh3* Part = State.Find(PartName);
							if (Part == nullptr) continue;
							for (int32 V : Part->VertexIndicesItr())
							{
								Bounds.Contain(Part->GetVertex(V));
							}
						}
						if (!Bounds.IsEmpty())
						{
							FKBoxElem Box;
							Box.Center = FVector((Bounds.Min + Bounds.Max) * 0.5);
							Box.X = static_cast<float>(Bounds.Max.X - Bounds.Min.X);
							Box.Y = static_cast<float>(Bounds.Max.Y - Bounds.Min.Y);
							Box.Z = static_cast<float>(Bounds.Max.Z - Bounds.Min.Z);
							Body->AggGeom.BoxElems.Add(Box);
						}
					}
					Body->CreatePhysicsMeshes();
				}
			}
		}

		// Material slots: one per used slot index (Slot0, Slot1, ...). The
		// "material" setting binds slot 0 and "material_override" binds by
		// slot index (both below).
		int32 SlotCount = 1;
		for (int32 S : OutFaceSlots) SlotCount = FMath::Max(SlotCount, S + 1);
		StaticMesh->GetStaticMaterials().SetNum(SlotCount);
		for (int32 S = 0; S < SlotCount; ++S)
		{
			StaticMesh->GetStaticMaterials()[S].MaterialSlotName = FName(*FString::Printf(TEXT("Slot%d"), S));
		}

		const FString MaterialPath = StrField(Settings, TEXT("material"));
		if (!MaterialPath.IsEmpty())
		{
			if (UMaterialInterface* Material = Cast<UMaterialInterface>(ForgeMindIR::ResolveObjectPath(MaterialPath)))
			{
				StaticMesh->SetMaterial(0, Material);
			}
			else
			{
				Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("Material '%s' not found"), *MaterialPath));
				return nullptr;
			}
		}
		const TSharedPtr<FJsonObject>* Overrides = nullptr;
		if (Settings->TryGetObjectField(TEXT("material_override"), Overrides) && Overrides != nullptr)
		{
			for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : (*Overrides)->Values)
			{
				const int32 Slot = FCString::Atoi(*Pair.Key);
				while (StaticMesh->GetStaticMaterials().Num() <= Slot)
				{
					StaticMesh->GetStaticMaterials().Add(FStaticMaterial());
				}
				const FString MatPath = Pair.Value->AsString();
				if (UMaterialInterface* Material = Cast<UMaterialInterface>(ForgeMindIR::ResolveObjectPath(MatPath)))
				{
					StaticMesh->SetMaterial(Slot, Material);
				}
			}
		}
		ForgeMindAssetSource::SetSnapshotSource(StaticMesh, FForgeMindSnapshotStore::DomainRootModeling(), Path);
		return StaticMesh;
	}
	// -----------------------------------------------------------------------
	// Handler
	// -----------------------------------------------------------------------

	class FModelingIRHandler : public IIRHandler
	{
	public:
		virtual void GetAssetTypes(TArray<FString>& OutAssetTypes) const override
		{
			OutAssetTypes.Add(TEXT("static_mesh"));
		}

		virtual UObject* Create(FIRApplyContext& Ctx) override { return ExecuteAndMaterialize(Ctx, nullptr); }
		virtual bool Update(UObject* Asset, FIRApplyContext& Ctx) override { return ExecuteAndMaterialize(Ctx, Asset) != nullptr; }

		virtual bool DeleteAsset(FIRApplyContext& Ctx) override
		{
			const bool bSnapshot = FForgeMindSnapshotStore::SnapshotExists(FForgeMindSnapshotStore::DomainRootModeling(), Ctx.Path);
			const bool bAsset = ForgeMindIR::AssetExists(Ctx.Path);
			if (!bAsset && !bSnapshot) { Ctx.Fail(TEXT("E103"), TEXT("Neither asset nor snapshot exists")); return false; }
			if (bAsset != bSnapshot) { Ctx.Fail(TEXT("E103"), TEXT("Asset/snapshot state inconsistent")); return false; }
			if (bAsset)
			{
				FString Err;
				if (!ForgeMindIR::DeleteAssetObject(Ctx.Path, Err)) { Ctx.Fail(TEXT("E016"), Err); return false; }
			}
			FString Err;
			if (!FForgeMindSnapshotStore::DeleteSnapshot(FForgeMindSnapshotStore::DomainRootModeling(), Ctx.Path, Err))
			{
				Ctx.Fail(TEXT("E016"), Err); return false;
			}
			return true;
		}

		virtual TSharedPtr<FJsonObject> Read(UObject* /*Asset*/, FIRApplyContext& Ctx) override
		{
			FString LoadError;
			TSharedPtr<FJsonObject> Snapshot = FForgeMindSnapshotStore::LoadSnapshot(
				FForgeMindSnapshotStore::DomainRootModeling(), Ctx.Path, LoadError);
			if (!Snapshot.IsValid())
			{
				Ctx.Fail(TEXT("E016"), LoadError + TEXT(" - apply the asset first"));
				return nullptr;
			}
			const TArray<TSharedPtr<FJsonValue>>* Pipeline = nullptr;
			const TArray<TSharedPtr<FJsonValue>>* FaceSlots = nullptr;
			const TSharedPtr<FJsonObject>* Settings = nullptr;
			Snapshot->TryGetArrayField(TEXT("pipeline"), Pipeline);
			Snapshot->TryGetArrayField(TEXT("face_slots"), FaceSlots);
			Snapshot->TryGetObjectField(TEXT("settings"), Settings);
			const FString CacheHash = ForgeMindIR::FirstString(Snapshot, { TEXT("cacheHash") });
			const int32 OpCount = Pipeline ? Pipeline->Num() : 0;

			TSharedPtr<FJsonObject> Out = MakeShared<FJsonObject>();
			// No 'path' in the definition: the asset path is not semantic truth
			// and would make A/B graph comparison differ for identical IR.
			Out->SetStringField(TEXT("assetType"), Ctx.AssetType);
			Out->SetNumberField(TEXT("opCount"), OpCount);
			Out->SetStringField(TEXT("cacheHash"), CacheHash);
			Out->SetField(TEXT("pipeline"), MakeShared<FJsonValueArray>(Pipeline ? *Pipeline : TArray<TSharedPtr<FJsonValue>>()));
			// Queryable face -> material slot mapping (per triangle, creation order).
			Out->SetField(TEXT("face_slots"), MakeShared<FJsonValueArray>(FaceSlots ? *FaceSlots : TArray<TSharedPtr<FJsonValue>>()));
			if (Settings != nullptr && Settings->IsValid())
			{
				Out->SetObjectField(TEXT("settings"), Settings->ToSharedRef());
			}
			return Out;
		}

	private:
		UObject* ExecuteAndMaterialize(FIRApplyContext& Ctx, UObject* Existing)
		{
			const TSharedPtr<FJsonObject> Definition = Ctx.Definition;
			if (!Definition.IsValid()) { Ctx.Fail(TEXT("E010"), TEXT("Modeling IR requires a definition")); return nullptr; }

			const TArray<TSharedPtr<FJsonValue>>* Pipeline = nullptr;
			Definition->TryGetArrayField(TEXT("pipeline"), Pipeline);
			// Canonical IR form: enum-like token params (axis / mode) are
			// lowercase (Sculta spelling: axis=z, mode="radial"). This is the
			// single normalization point - apply_asset_ir and ir_add_step
			// re-applies both land here before the pipeline executes and the
			// snapshot is written, so every entry path converges on one form.
			// Free-form strings (names, text) stay verbatim - case-sensitive.
			if (Pipeline != nullptr)
			{
				// Canonical defaults (modeling DSL syntax doc section 3.2), mirrored in the C#
				// ModelingTranslator. Fill omitted params so canonical IR is
				// independent of whether a default was written out. axis token
				// defaults are lowercase z, matching the A-side convention.
				static const TMap<FString, TArray<TPair<FString, TSharedPtr<FJsonValue>>>> Defaults = []
				{
					TMap<FString, TArray<TPair<FString, TSharedPtr<FJsonValue>>>> T;
					const auto Num = [](double V) { return MakeShared<FJsonValueNumber>(V); };
					const auto Bool = [](bool V) { return MakeShared<FJsonValueBoolean>(V); };
					const auto Str = [](const TCHAR* V) { return MakeShared<FJsonValueString>(V); };
					T.Add(TEXT("cylinder"), { { TEXT("segments"), Num(32) }, { TEXT("axis"), Str(TEXT("z")) } });
					T.Add(TEXT("cone"), { { TEXT("segments"), Num(32) } });
					T.Add(TEXT("sphere"), { { TEXT("segments"), Num(32) } });
					T.Add(TEXT("icosphere"), { { TEXT("subdiv"), Num(1) } });
					T.Add(TEXT("torus"), { { TEXT("segments"), Num(32) } });
					T.Add(TEXT("revolve"), { { TEXT("segments"), Num(32) } });
					T.Add(TEXT("loft"), { { TEXT("t"), Num(0) } });
					T.Add(TEXT("sheet"), { { TEXT("t"), Num(0.02) }, { TEXT("closed"), Bool(false) } });
					T.Add(TEXT("arc_tube"), { { TEXT("start"), Num(-90) }, { TEXT("end"), Num(90) } });
					T.Add(TEXT("bevel"), { { TEXT("segments"), Num(1) } });
					T.Add(TEXT("inset"), { { TEXT("depth"), Num(0) } });
					T.Add(TEXT("radial"), { { TEXT("axis"), Str(TEXT("z")) } });
					T.Add(TEXT("shell"), { { TEXT("open_top"), Bool(true) } });
					T.Add(TEXT("subsurf"), { { TEXT("levels"), Num(1) }, { TEXT("crease"), Bool(false) } });
					T.Add(TEXT("solidify"), { { TEXT("offset"), Num(-1.0) }, { TEXT("open_top"), Bool(false) } });
					T.Add(TEXT("deform"), { { TEXT("angle"), Num(45) }, { TEXT("factor"), Num(0.5) }, { TEXT("subdivs"), Num(0) } });
					T.Add(TEXT("bezier"), { { TEXT("segs"), Num(24) } });
					T.Add(TEXT("nurbs"), { { TEXT("degree"), Num(3) }, { TEXT("segs"), Num(32) } });
					T.Add(TEXT("sweep"), { { TEXT("scale_end"), Num(1.0) }, { TEXT("twist"), Num(0.0) }, { TEXT("closed"), Bool(false) } });
					T.Add(TEXT("remesh"), { { TEXT("voxel_size"), Num(0.0) } });
					T.Add(TEXT("decimate"), { { TEXT("ratio"), Num(0.5) } });
					T.Add(TEXT("bisect"), { { TEXT("offset"), Num(0.0) }, { TEXT("clear_inner"), Bool(false) } });
					T.Add(TEXT("unwrap"), { { TEXT("angle"), Num(45) }, { TEXT("margin"), Num(0.01) } });
					T.Add(TEXT("tangents"), { { TEXT("axis"), Str(TEXT("z")) } });
					T.Add(TEXT("smooth"), { { TEXT("angle"), Num(35) }, { TEXT("weighted"), Bool(true) } });
					T.Add(TEXT("mat"), { { TEXT("metallic"), Num(0) }, { TEXT("roughness"), Num(0.5) }, { TEXT("alpha"), Num(1) }, { TEXT("transmission"), Num(0) }, { TEXT("double_sided"), Bool(false) } });
					T.Add(TEXT("color"), { { TEXT("a"), Num(1.0) } });
					T.Add(TEXT("vcolor"), { { TEXT("ambient"), Num(0.35) }, { TEXT("steps"), Num(0) }, { TEXT("ao"), Num(0) }, { TEXT("multiply"), Bool(false) } });
					T.Add(TEXT("v_color"), { { TEXT("ambient"), Num(0.35) }, { TEXT("steps"), Num(0) }, { TEXT("ao"), Num(0) }, { TEXT("multiply"), Bool(false) } });
					return T;
				}();
				for (const TSharedPtr<FJsonValue>& StepValue : *Pipeline)
				{
					const TSharedPtr<FJsonObject> Step = StepValue->AsObject();
					if (!Step.IsValid()) continue;
					FString Op;
					Step->TryGetStringField(TEXT("op"), Op);
					if (Op == TEXT("v_color"))
					{
						Op = TEXT("vcolor");
						Step->SetStringField(TEXT("op"), Op);
					}
					if (const TArray<TPair<FString, TSharedPtr<FJsonValue>>>* Defs = Defaults.Find(Op))
					{
						for (const TPair<FString, TSharedPtr<FJsonValue>>& D : *Defs)
						{
							if (!Step->HasField(D.Key)) Step->SetField(D.Key, D.Value);
						}
					}
					for (const TCHAR* TokenKey : { TEXT("axis"), TEXT("mode") })
					{
						FString Token;
						if (Step->TryGetStringField(TokenKey, Token))
						{
							const FString Lower = Token.ToLower();
							if (Lower != Token)
							{
								Step->SetStringField(TokenKey, Lower);
							}
						}
					}
					// Canonical key order: FJsonObject is a TMap whose iteration
					// order follows insertion, so a default appended at the end
					// (B side) vs written in place (A side) serializes differently
					// even though the values match. Rebuild every step's keys in
					// sorted order so both entry paths produce identical bytes.
					TArray<TPair<FString, TSharedPtr<FJsonValue>>> Sorted;
					Sorted.Reserve(Step->Values.Num());
					for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Step->Values)
					{
						Sorted.Add(Pair);
					}
					Sorted.Sort([](const TPair<FString, TSharedPtr<FJsonValue>>& A,
						const TPair<FString, TSharedPtr<FJsonValue>>& B)
					{
						return A.Key.Compare(B.Key, ESearchCase::CaseSensitive) < 0;
					});
					Step->Values.Empty();
					for (const TPair<FString, TSharedPtr<FJsonValue>>& Pair : Sorted)
					{
						Step->Values.Add(Pair.Key, Pair.Value);
					}
				}
			}
			TArray<TSharedPtr<FJsonValue>> Empty;
			// Incremental source: settings.source references another modeling
			// snapshot ("based on X do Y"). Execute the source pipeline first
			// so later steps can address its parts, while the snapshot written
			// for this asset keeps only its own declared pipeline.
			TArray<TSharedPtr<FJsonValue>> EffectivePipeline;
			const TSharedPtr<FJsonObject>* SourceSettings = nullptr;
			Definition->TryGetObjectField(TEXT("settings"), SourceSettings);
			if (SourceSettings && SourceSettings->IsValid())
			{
				FString SourcePath;
				if ((*SourceSettings)->TryGetStringField(TEXT("source"), SourcePath) && !SourcePath.IsEmpty())
				{
					FString SourceError;
					TSharedPtr<FJsonObject> SourceSnapshot = FForgeMindSnapshotStore::LoadSnapshot(
						FForgeMindSnapshotStore::DomainRootModeling(), SourcePath, SourceError);
					if (!SourceSnapshot.IsValid())
					{
						Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("source '%s' not found: %s"), *SourcePath, *SourceError));
						return nullptr;
					}
					const TArray<TSharedPtr<FJsonValue>>* SourcePipeline = nullptr;
					SourceSnapshot->TryGetArrayField(TEXT("pipeline"), SourcePipeline);
					if (SourcePipeline != nullptr)
					{
						EffectivePipeline.Append(*SourcePipeline);
					}
				}
			}
			if (Pipeline != nullptr)
			{
				EffectivePipeline.Append(*Pipeline);
			}
			FMeshState State;
			if (!ExecutePipeline(EffectivePipeline, State, Ctx)) return nullptr;

			// An empty pipeline is a valid stepping container: A-side construction
			// creates the asset first, then ir_add_step appends operations. Allow it.
			TArray<int32> FaceSlots;
			const TSharedPtr<FJsonObject>* SettingsPtr = nullptr;
			Definition->TryGetObjectField(TEXT("settings"), SettingsPtr);
			static const TSharedRef<FJsonObject> DefaultSettings = MakeShared<FJsonObject>();
			const TSharedRef<FJsonObject> Settings = (SettingsPtr && SettingsPtr->IsValid()) ? SettingsPtr->ToSharedRef() : DefaultSettings;

			UStaticMesh* Mesh = MaterializeStaticMesh(Ctx.Path, State, Ctx, Settings, FaceSlots);
			if (Mesh == nullptr) return nullptr;

			// Snapshot: normalized canonical IR + cacheHash (non-semantic evidence).
			TSharedRef<FJsonObject> Snapshot = MakeShared<FJsonObject>();
			Snapshot->SetStringField(TEXT("assetType"), Ctx.AssetType);
			Snapshot->SetStringField(TEXT("path"), Ctx.Path);
			Snapshot->SetField(TEXT("pipeline"), MakeShared<FJsonValueArray>(Pipeline ? *Pipeline : Empty));
			// face_slots: per-triangle material slot index in materialization
			// order (deterministic) - the queryable face->slot mapping.
			TArray<TSharedPtr<FJsonValue>> SlotValues;
			SlotValues.Reserve(FaceSlots.Num());
			for (int32 S : FaceSlots)
			{
				SlotValues.Add(MakeShared<FJsonValueNumber>((double)S));
			}
			Snapshot->SetField(TEXT("face_slots"), MakeShared<FJsonValueArray>(SlotValues));
			if (SettingsPtr && SettingsPtr->IsValid()) Snapshot->SetObjectField(TEXT("settings"), Settings);
			const FString CacheHash = MeshCacheHash(State);
			Snapshot->SetStringField(TEXT("cacheHash"), CacheHash);
			FString SnapshotError;
			if (!FForgeMindSnapshotStore::SaveSnapshot(FForgeMindSnapshotStore::DomainRootModeling(), Ctx.Path, Snapshot, SnapshotError))
			{
				Ctx.Fail(TEXT("E016"), SnapshotError);
				return nullptr;
			}
			Ctx.Extra->SetStringField(TEXT("cacheHash"), CacheHash);
			return Mesh;
		}
	};
}

TSharedRef<IIRHandler> MakeModelingIRHandler()
{
	return MakeShared<FModelingIRHandler>();
}

// ---------------------------------------------------------------------------
// Level placement handler (level_placement asset type).
// A placement record is a level-level asset: its canonical IR is the ordered
// placements array (Mesh path + transform). It has no StaticMesh geometry of
// its own, so execution just persists the placements IR to the modeling
// snapshot store; the referenced meshes are produced by static_mesh assets in
// the same batch. This keeps A/B comparison at the canonical IR level.
// ---------------------------------------------------------------------------
class FLevelPlacementIRHandler : public IIRHandler
{
public:
	virtual void GetAssetTypes(TArray<FString>& OutAssetTypes) const override
	{
		OutAssetTypes.Add(TEXT("level_placement"));
	}

	virtual UObject* Create(FIRApplyContext& Ctx) override
	{
		if (!WriteSnapshot(Ctx))
		{
			return nullptr;
		}
		UObject* Carrier = ForgeMindIR::CreateAssetInstance(UDataAsset::StaticClass(), Ctx.Path, Ctx.bOverwrite);
		if (Carrier == nullptr && !ForgeMindIR::AssetExists(Ctx.Path))
		{
			Ctx.Fail(TEXT("E010"), FString::Printf(TEXT("failed to create level_placement carrier at %s"), *Ctx.Path));
			return nullptr;
		}
		// The snapshot is the semantic truth; make the carrier point at it.
		ForgeMindAssetSource::SetSnapshotSource(Carrier, FForgeMindSnapshotStore::DomainRootModeling(), Ctx.Path);
		return Carrier != nullptr ? Carrier : ForgeMindIR::LoadAsset(Ctx.Path);
	}

	virtual bool Update(UObject* /*Asset*/, FIRApplyContext& Ctx) override
	{
		return WriteSnapshot(Ctx);
	}

	virtual bool DeleteAsset(FIRApplyContext& Ctx) override
	{
		const bool bSnapshot = FForgeMindSnapshotStore::SnapshotExists(FForgeMindSnapshotStore::DomainRootModeling(), Ctx.Path);
		const bool bAsset = ForgeMindIR::AssetExists(Ctx.Path);
		if (!bAsset && !bSnapshot) { Ctx.Fail(TEXT("E103"), TEXT("Neither asset nor snapshot exists")); return false; }
		if (bAsset)
		{
			FString Err;
			if (!ForgeMindIR::DeleteAssetObject(Ctx.Path, Err)) { Ctx.Fail(TEXT("E016"), Err); return false; }
		}
		if (bSnapshot)
		{
			FString Err;
			if (!FForgeMindSnapshotStore::DeleteSnapshot(FForgeMindSnapshotStore::DomainRootModeling(), Ctx.Path, Err))
			{
				Ctx.Fail(TEXT("E016"), Err); return false;
			}
		}
		return true;
	}

	virtual TSharedPtr<FJsonObject> Read(UObject* /*Asset*/, FIRApplyContext& Ctx) override
	{
		FString LoadError;
		TSharedPtr<FJsonObject> Snapshot = FForgeMindSnapshotStore::LoadSnapshot(
			FForgeMindSnapshotStore::DomainRootModeling(), Ctx.Path, LoadError);
		if (!Snapshot.IsValid())
		{
			Ctx.Fail(TEXT("E016"), LoadError + TEXT(" - apply the asset first"));
			return nullptr;
		}
		const TArray<TSharedPtr<FJsonValue>>* Placements = nullptr;
		Snapshot->TryGetArrayField(TEXT("placements"), Placements);
		const FString CacheHash = ForgeMindIR::FirstString(Snapshot, { TEXT("cacheHash") });

		TSharedPtr<FJsonObject> Out = MakeShared<FJsonObject>();
		Out->SetStringField(TEXT("assetType"), Ctx.AssetType);
		Out->SetNumberField(TEXT("opCount"), 0);
		Out->SetStringField(TEXT("cacheHash"), CacheHash);
		Out->SetField(TEXT("placements"), MakeShared<FJsonValueArray>(Placements ? *Placements : TArray<TSharedPtr<FJsonValue>>()));
		const TSharedPtr<FJsonObject>* Settings = nullptr;
		if (Snapshot->TryGetObjectField(TEXT("settings"), Settings) && Settings != nullptr && Settings->IsValid())
		{
			Out->SetObjectField(TEXT("settings"), Settings->ToSharedRef());
		}
		return Out;
	}

private:
	bool WriteSnapshot(FIRApplyContext& Ctx) const
	{
		const TSharedPtr<FJsonObject> Definition = Ctx.Definition;
		if (!Definition.IsValid())
		{
			Ctx.Fail(TEXT("E010"), TEXT("level_placement IR requires a definition"));
			return false;
		}
		const TArray<TSharedPtr<FJsonValue>>* Placements = nullptr;
		if (!Definition->TryGetArrayField(TEXT("placements"), Placements))
		{
			Ctx.Fail(TEXT("E010"), TEXT("level_placement requires a placements array"));
			return false;
		}

		TSharedRef<FJsonObject> Snapshot = MakeShared<FJsonObject>();
		Snapshot->SetStringField(TEXT("assetType"), Ctx.AssetType);
		Snapshot->SetStringField(TEXT("path"), Ctx.Path);
		Snapshot->SetField(TEXT("placements"), MakeShared<FJsonValueArray>(*Placements));
		const TSharedPtr<FJsonObject>* SettingsPtr = nullptr;
		if (Definition->TryGetObjectField(TEXT("settings"), SettingsPtr) && SettingsPtr && SettingsPtr->IsValid())
		{
			Snapshot->SetObjectField(TEXT("settings"), SettingsPtr->ToSharedRef());
		}
		Snapshot->SetStringField(TEXT("cacheHash"), TEXT(""));
		FString SnapshotError;
		if (!FForgeMindSnapshotStore::SaveSnapshot(FForgeMindSnapshotStore::DomainRootModeling(), Ctx.Path, Snapshot, SnapshotError))
		{
			Ctx.Fail(TEXT("E016"), SnapshotError);
			return false;
		}
		return true;
	}
};

TSharedRef<IIRHandler> MakeLevelPlacementIRHandler()
{
	return MakeShared<FLevelPlacementIRHandler>();
}
