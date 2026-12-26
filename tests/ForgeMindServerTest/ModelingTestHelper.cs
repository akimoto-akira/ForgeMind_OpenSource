// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;
using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test;

/// <summary>
/// Shared helpers for Modeling (hard-surface) test cases. Mirrors the
/// ImageTestHelper pattern: A side builds via MCP step commands, B side via
/// DSL, then both are compared at the canonical IR level.
/// </summary>
public static class ModelingTestHelper
{
    /// <summary>Creates a static_mesh / level_placement asset with an initial pipeline.</summary>
    public static JsonNode ApplyModelingCreate(TestContext ctx, string path, object[] pipeline,
        object? settings = null, string note = "")
    {
        var definition = new Dictionary<string, object?>
        {
            ["pipeline"] = pipeline,
        };
        var assetType = "static_mesh";
        if (settings is Dictionary<string, object?> dict)
        {
            foreach (var kv in dict)
            {
                if (kv.Key == "__assetType" && kv.Value is string s)
                {
                    assetType = s;
                }
                else
                {
                    definition[kv.Key] = kv.Value;
                }
            }
        }
        var payload = new Dictionary<string, object?>
        {
            ["assetType"] = assetType,
            ["path"] = path,
            ["mode"] = "create",
            ["save"] = true,
            ["definition"] = definition,
            ["domain"] = "modeling",
        };
        var response = EditorCall(ctx, "apply_asset_ir", payload);
        StepOk(ctx, response, "success", note.Length > 0 ? note : $"apply_asset_ir create {path}");
        return response;
    }

    /// <summary>
    /// Idempotent prerequisite material asset (material domain). Materials are
    /// infrastructure for modeling cases, not the assets under test here.
    /// </summary>
    public static void EnsureMaterial(TestContext ctx, string path)
    {
        var existing = EditorCall(ctx, "get_asset_info", new { path = path });
        if (GetBool(existing, "found"))
        {
            return;
        }
        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = path,
            domain = "Surface",
            blendMode = "Opaque",
        }), "created", $"create_material {path}");
        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = path }),
            "compiled", $"compile_material {path}");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = path }),
            "saved", $"save_asset {path}");
    }

    /// <summary>
    /// Idempotent PBR material whose constants mirror a modeling case's
    /// Mat / Color declaration, so the declared color, metallic, roughness
    /// and emissive are actually visible in the UE viewport. Null metallic or
    /// roughness leaves that pin at its material default.
    /// </summary>
    public static void EnsurePbrMaterial(TestContext ctx, string path,
        double[] color, double? metallic = null, double? roughness = null, double[]? emissive = null)
    {
        var existing = EditorCall(ctx, "get_asset_info", new { path = path });
        if (GetBool(existing, "found"))
        {
            return;
        }
        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = path,
            domain = "Surface",
            blendMode = "Opaque",
        }), "created", $"create_material {path}");

        string colId = BlueprintTestHelper.ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = path,
            expressionClass = "MaterialExpressionConstant3Vector",
            constant = $"(R={color[0]},G={color[1]},B={color[2]})",
        }), $"add BaseColor({color[0]},{color[1]},{color[2]})");
        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = path,
            fromExpression = colId,
            fromPin = "",
            toExpression = "Material",
            toPin = "BaseColor",
        }), "connected", $"connect BaseColor -> {path}");

        if (metallic.HasValue)
        {
            string metId = BlueprintTestHelper.ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
            {
                path = path,
                expressionClass = "MaterialExpressionConstant",
                R = metallic.Value,
            }), $"add Metallic({metallic.Value})");
            StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
            {
                path = path,
                fromExpression = metId,
                fromPin = "",
                toExpression = "Material",
                toPin = "Metallic",
            }), "connected", $"connect Metallic -> {path}");
        }

        if (roughness.HasValue)
        {
            string roughId = BlueprintTestHelper.ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
            {
                path = path,
                expressionClass = "MaterialExpressionConstant",
                R = roughness.Value,
            }), $"add Roughness({roughness.Value})");
            StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
            {
                path = path,
                fromExpression = roughId,
                fromPin = "",
                toExpression = "Material",
                toPin = "Roughness",
            }), "connected", $"connect Roughness -> {path}");
        }

        if (emissive != null)
        {
            string emId = BlueprintTestHelper.ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
            {
                path = path,
                expressionClass = "MaterialExpressionConstant3Vector",
                constant = $"(R={emissive[0]},G={emissive[1]},B={emissive[2]})",
            }), $"add Emissive({emissive[0]},{emissive[1]},{emissive[2]})");
            StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
            {
                path = path,
                fromExpression = emId,
                fromPin = "",
                toExpression = "Material",
                toPin = "EmissiveColor",
            }), "connected", $"connect EmissiveColor -> {path}");
        }

        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = path }),
            "compiled", $"compile_material {path}");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = path }),
            "saved", $"save_asset {path}");
    }

    /// <summary>
    /// Idempotent material that displays the mesh's baked vertex colors
    /// (VColor pipeline statement) on BaseColor.
    /// </summary>
    public static void EnsureVertexColorMaterial(TestContext ctx, string path)
    {
        var existing = EditorCall(ctx, "get_asset_info", new { path = path });
        if (GetBool(existing, "found"))
        {
            return;
        }
        StepOk(ctx, EditorCall(ctx, "create_material", new
        {
            path = path,
            domain = "Surface",
            blendMode = "Opaque",
        }), "created", $"create_material {path}");
        string vcId = BlueprintTestHelper.ExpressionId(ctx, EditorCall(ctx, "add_material_expression", new
        {
            path = path,
            expressionClass = "MaterialExpressionVertexColor",
        }), "add VertexColor");
        StepOk(ctx, EditorCall(ctx, "connect_material_pins", new
        {
            path = path,
            fromExpression = vcId,
            fromPin = "",
            toExpression = "Material",
            toPin = "BaseColor",
        }), "connected", $"connect VertexColor -> {path}");
        StepOk(ctx, EditorCall(ctx, "compile_material", new { path = path }),
            "compiled", $"compile_material {path}");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = path }),
            "saved", $"save_asset {path}");
    }

    /// <summary>Creates a level_placement asset with placements (no pipeline).</summary>
    public static JsonNode ApplyPlacementCreate(TestContext ctx, string path, object[] placements, string note = "")
    {
        var payload = new Dictionary<string, object?>
        {
            ["assetType"] = "level_placement",
            ["path"] = path,
            ["mode"] = "create",
            ["save"] = true,
            ["definition"] = new Dictionary<string, object?> { ["placements"] = placements },
            ["domain"] = "modeling",
        };
        var response = EditorCall(ctx, "apply_asset_ir", payload);
        StepOk(ctx, response, "success", note.Length > 0 ? note : $"apply_asset_ir placement create {path}");
        return response;
    }

    /// <summary>Appends one pipeline step (A-side stepping). Params go in the nested 'params' object.</summary>
    public static void AddModelingStep(TestContext ctx, string path, string op, string? name, object? parameters,
        string note = "")
    {
        var payload = new Dictionary<string, object?>
        {
            ["path"] = path,
            ["domain"] = "modeling",
            ["op"] = op,
        };
        if (!string.IsNullOrEmpty(name))
        {
            payload["name"] = name;
        }
        if (parameters != null)
        {
            // Enum-like token params (axis / mode) canonicalize to lowercase
            // (Sculta spelling), mirroring the translator so A-side step
            // payloads and B-side DSL declarations converge on one canonical
            // IR string. Free-form strings (names) stay verbatim.
            var node = System.Text.Json.JsonSerializer.SerializeToNode(parameters);
            if (node is JsonObject obj)
            {
                foreach (var tokenKey in new[] { "axis", "mode" })
                {
                    if (obj[tokenKey] is JsonValue token && token.TryGetValue<string>(out var s))
                    {
                        obj[tokenKey] = JsonValue.Create(s.ToLowerInvariant());
                    }
                }
            }
            payload["params"] = node;
        }
        var response = EditorCall(ctx, "ir_add_step", payload);
        StepOk(ctx, response, "added", note.Length > 0 ? note : $"ir_add_step {op} {name}");
    }

    /// <summary>Editor-mode parameter write-back on one step (by stepId).</summary>
    public static void SetModelingStepParam(TestContext ctx, string path, string stepId, string param, object value,
        string note = "")
    {
        // Same enum-token canonicalization as AddModelingStep.
        if ((param == "axis" || param == "mode") && value is string s)
        {
            value = s.ToLowerInvariant();
        }
        var payload = new Dictionary<string, object?>
        {
            ["path"] = path,
            ["domain"] = "modeling",
            ["stepId"] = stepId,
            ["param"] = param,
            ["value"] = value,
        };
        var response = EditorCall(ctx, "ir_set_step_param", payload);
        StepOk(ctx, response, "success", note.Length > 0 ? note : $"ir_set_step_param {param}={value}");
    }

    /// <summary>get_asset_ir level=graph response for one modeling asset.</summary>
    public static JsonNode ModelingGraph(TestContext ctx, string path, string note = "") =>
        EditorCall(ctx, "get_asset_ir", new { path, level = "graph" });

    /// <summary>get_asset_ir level=full response for one modeling asset.</summary>
    public static JsonNode FullModelingIR(TestContext ctx, string path, string note = "") =>
        EditorCall(ctx, "get_asset_ir", new { path, level = "full" });

    /// <summary>get_asset_ir level=summary response for one modeling asset.</summary>
    public static JsonNode ModelingSummary(TestContext ctx, string path, string note = "") =>
        EditorCall(ctx, "get_asset_ir", new { path, level = "summary" });

    /// <summary>Normalized graph view: response node minus path, minus cacheHash, numbers rebuilt.</summary>
    public static string NormalizedModelingGraphText(TestContext ctx, string path)
    {
        var graph = ModelingGraph(ctx, path);
        StepOk(ctx, graph, "success", $"get_asset_ir graph {path}");
        return NormalizedViewText(graph);
    }

    /// <summary>Normalized full IR view (pipeline + settings) for A/B comparison.</summary>
    public static string NormalizedModelingIRText(TestContext ctx, string path)
    {
        var full = FullModelingIR(ctx, path);
        StepOk(ctx, full, "success", $"get_asset_ir full {path}");
        return NormalizedViewText(full);
    }

    private static string NormalizedViewText(JsonNode response)
    {
        var ir = response["response"]?.DeepClone();
        if (ir is not JsonObject obj)
        {
            return "";
        }
        obj.Remove("path");
        RemoveCacheHashProperties(obj);
        return RebuildNumbers(obj).ToJsonString();
    }

    private static void RemoveCacheHashProperties(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                obj.Remove("cacheHash");
                obj.Remove("geometryHash");
                foreach (var property in obj)
                {
                    RemoveCacheHashProperties(property.Value);
                }
                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    RemoveCacheHashProperties(item);
                }
                break;
        }
    }

    private static JsonNode? RebuildNumbers(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            var copy = new JsonObject();
            foreach (var property in obj)
            {
                copy[property.Key] = RebuildNumbers(property.Value);
            }
            return copy;
        }
        if (node is JsonArray array)
        {
            var copy = new JsonArray();
            foreach (var item in array)
            {
                copy.Add(RebuildNumbers(item));
            }
            return copy;
        }
        if (node is JsonValue value && value.TryGetValue<double>(out var number))
        {
            return JsonValue.Create(number);
        }
        return node?.DeepClone();
    }

    /// <summary>A/B equivalence at graph level: normalized views byte-identical.</summary>
    public static void AssertModelingGraphsEqual(TestContext ctx, string pathA, string pathB)
    {
        string a = NormalizedModelingGraphText(ctx, pathA);
        string b = NormalizedModelingGraphText(ctx, pathB);
        ctx.AssertTrue(a == b,
            $"A/B canonical IR mismatch between {pathA} and {pathB} (normalized graph views differ)");
    }

    /// <summary>A/B equivalence at full level: pipeline + settings byte-identical.</summary>
    public static void AssertModelingIRsEqual(TestContext ctx, string pathA, string pathB)
    {
        string a = NormalizedModelingIRText(ctx, pathA);
        string b = NormalizedModelingIRText(ctx, pathB);
        ctx.AssertTrue(a == b,
            $"A/B canonical IR mismatch between {pathA} and {pathB} (normalized full IR views differ)");
    }

    /// <summary>Assert a modeling command was refused with a specific error code.</summary>
    public static void AssertModelingRefused(TestContext ctx, JsonNode response, string flag, string expectedCode, string note)
    {
        var body = response["response"] ?? response;
        ctx.AssertTrue(!(body[flag]?.GetValue<bool>() ?? true),
            $"{note}: expected refusal (flag {flag}=false)");
        var code = body["errorCode"]?.GetValue<string>() ?? "";
        if (!string.IsNullOrEmpty(expectedCode))
        {
            ctx.AssertTrue(code == expectedCode,
                $"{note}: expected errorCode {expectedCode}, got '{code}'");
        }
    }
}
