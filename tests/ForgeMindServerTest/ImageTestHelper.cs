// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text.Json.Nodes;

namespace ForgeMindServer.Test;

// =========================================================================
// Image authoring test helper - the shared stepping / readback vocabulary
// for the Task/UE5_0 image cases (Tasks/UE_5.0 image authoring).
//
// A-side stepping writes canonical IR through apply_asset_ir (create with
// canvas + empty pipeline) and then ir_add_step per operation - one command
// per step, exactly like the blueprint-side add_blueprint_node pattern.
// ir_set_step_param covers the editor-mode parameter write-back cases.
// get_asset_ir level=graph is the readback channel for the canonical IR
// assertions; level=full additionally carries canvas / output for the
// canvas-and-output cases. cacheHash is stripped before any A/B
// comparison because it is a cache-consistency evidence, not semantic
// truth.
// =========================================================================

public static class ImageTestHelper
{
    /// <summary>The A-side canvas declaration (canonical snake_case payload).</summary>
    public static object ImageCanvas(int width, int height, string colorSpace, double[] background, bool tileable) =>
        new { width, height, color_space = colorSpace, background, tileable };

    /// <summary>
    /// The A-side output declaration (canonical snake_case payload). Address
    /// modes are only emitted when declared - the DSL side omits them for
    /// defaults, and the A/B comparison requires both sides to carry the
    /// same declared shape (executor defaults: Wrap / mip_gen=true).
    /// </summary>
    public static object ImageOutput(bool srgb, bool mipGen, string compression, string? addressX = null, string? addressY = null)
    {
        var output = new Dictionary<string, object?>
        {
            ["srgb"] = srgb,
            ["mip_gen"] = mipGen,
            ["compression"] = compression,
        };
        if (addressX is not null)
        {
            output["address_x"] = addressX;
        }
        if (addressY is not null)
        {
            output["address_y"] = addressY;
        }
        return output;
    }

    /// <summary>
    /// Creates the texture asset with the canvas / output and an (initially
    /// often empty) pipeline. save=true so the asset persists for later
    /// get_asset_ir calls.
    /// </summary>
    public static JsonNode ApplyImageCreate(TestContext ctx, string path, string assetType,
        object canvas, object output, object[] pipeline, object[]? maps = null, string note = "")
    {
        var definition = new Dictionary<string, object?>
        {
            ["canvas"] = canvas,
            ["output"] = output,
            ["pipeline"] = pipeline,
        };
        if (maps != null)
        {
            definition["maps"] = maps;
        }
        var payload = new Dictionary<string, object?>
        {
            ["assetType"] = assetType,
            ["path"] = path,
            ["mode"] = "create",
            ["save"] = true,
            ["definition"] = definition,
        };
        var response = BlueprintTestHelper.EditorCall(ctx, "apply_asset_ir", payload);
        BlueprintTestHelper.StepOk(ctx, response, "success", note.Length > 0 ? note : $"apply_asset_ir create {path}");
        return response;
    }

    /// <summary>Appends one pipeline step (A-side stepping; appends at the end).</summary>
    public static void AddImageStep(TestContext ctx, string path, string op, string? name, object? parameters,
        string? afterStepId = null, string note = "")
    {
        var payload = new Dictionary<string, object?>
        {
            ["path"] = path,
            ["op"] = op,
        };
        if (!string.IsNullOrEmpty(name))
        {
            payload["name"] = name;
        }
        if (parameters != null)
        {
            payload["params"] = parameters;
        }
        if (!string.IsNullOrEmpty(afterStepId))
        {
            payload["afterStepId"] = afterStepId;
        }
        var response = BlueprintTestHelper.EditorCall(ctx, "ir_add_step", payload);
        BlueprintTestHelper.StepOk(ctx, response, "added", note.Length > 0 ? note : $"ir_add_step {op} {name}");
    }

    /// <summary>Editor-mode parameter write-back on one step (by stepId).</summary>
    public static void SetImageStepParam(TestContext ctx, string path, string stepId, string param, object value, string note = "")
    {
        var payload = new Dictionary<string, object?>
        {
            ["path"] = path,
            ["stepId"] = stepId,
            ["param"] = param,
            ["value"] = value,
        };
        var response = BlueprintTestHelper.EditorCall(ctx, "ir_set_step_param", payload);
        BlueprintTestHelper.StepOk(ctx, response, "set", note.Length > 0 ? note : $"ir_set_step_param {stepId}.{param}");
    }

    /// <summary>Lists the editor-state pipeline steps with their stepIds.</summary>
    public static JsonNode ListImageSteps(TestContext ctx, string path) =>
        BlueprintTestHelper.EditorCall(ctx, "ir_list_steps", new { path });

    /// <summary>The stepId of the last pipeline step (stepping chains use it as afterStepId).</summary>
    public static string LastImageStepId(TestContext ctx, string path)
    {
        var steps = ListImageSteps(ctx, path);
        // EditorCall returns the ToolResult envelope: business fields live under
        // "response", the same shape GetBool/GetStr and every other caller use.
        var array = steps["response"]?["steps"]?.AsArray();
        if (array == null || array.Count == 0)
        {
            ctx.AssertTrue(false, $"ir_list_steps {path}: no steps to chain from");
            return "";
        }
        return array[^1]["stepId"]?.GetValue<string>() ?? "";
    }

    /// <summary>get_asset_ir level=graph response for one image asset.</summary>
    public static JsonNode ImageGraph(TestContext ctx, string path) =>
        BlueprintTestHelper.EditorCall(ctx, "get_asset_ir", new { path, level = "graph" });

    /// <summary>
    /// Map roles in declaration order, read structurally from definition.maps.
    /// Do not scan the whole graph text for a role value: a map role is often
    /// also a pipeline step name, so a text IndexOf hits the pipeline instead
    /// of the map and makes the order check fail against a correct IR.
    /// </summary>
    public static string[] MapRolesInOrder(TestContext ctx, string path)
    {
        var graph = ImageGraph(ctx, path);
        var maps = graph["response"]?["definition"]?["maps"]?.AsArray();
        ctx.AssertTrue(maps is not null, $"get_asset_ir {path}: definition carries no maps array");
        var roles = new List<string>();
        foreach (var map in maps!)
        {
            roles.Add(map?["role"]?.GetValue<string>() ?? "");
        }
        return roles.ToArray();
    }

    /// <summary>get_asset_ir level=full response (canvas + output + pipeline + sources + maps).</summary>
    public static JsonNode FullImageIR(TestContext ctx, string path) =>
        BlueprintTestHelper.EditorCall(ctx, "get_asset_ir", new { path, level = "full" });

    /// <summary>
    /// get_asset_ir level=graph JSON text of the canonical IR view:
    /// the editor tool's <c>response</c> node with the asset path removed
    /// (output asset paths take no part in A/B - combined pipeline topic 2; the two sides differ by naming convention)
    /// and every cacheHash property removed (cache-consistency evidence,
    /// not semantic truth).
    /// </summary>
    public static string NormalizedImageGraphText(TestContext ctx, string path)
    {
        var graph = ImageGraph(ctx, path);
        BlueprintTestHelper.StepOk(ctx, graph, "success", $"get_asset_ir graph {path}");
        return NormalizedViewText(graph);
    }

    /// <summary>
    /// get_asset_ir level=full JSON text with the same normalization - the
    /// normalized A/B view that also covers canvas / output (used by the
    /// canvas-and-output cases where graph level alone is not enough).
    /// </summary>
    public static string NormalizedImageIRText(TestContext ctx, string path)
    {
        var full = FullImageIR(ctx, path);
        BlueprintTestHelper.StepOk(ctx, full, "success", $"get_asset_ir full {path}");
        return NormalizedViewText(full);
    }

    /// <summary>
    /// The A/B comparison view: the editor tool's <c>response</c> node
    /// (EditorCall returns ToolResult.Data = { projectFile, action, response }
    /// - response sits at the root, not under data) minus path, with every
    /// cacheHash property removed and numbers rebuilt to shortest round-trip
    /// form. The transport envelope (projectFile/action) carries no canonical
    /// semantics, and the two sides' paths differ by design - both must stay
    /// out of the comparison.
    /// </summary>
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

    /// <summary>Removes every cacheHash property, at any depth (structural, not string surgery).</summary>
    private static void RemoveCacheHashProperties(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                obj.Remove("cacheHash");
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

    /// <summary>
    /// Rebuilds the node tree so every number is re-emitted in .NET's
    /// shortest round-trip form. UE's JSON serializer writes doubles with
    /// 17 significant digits ("0.35" arrives as "0.34999999999999998") and
    /// JsonElement preserves that raw text on write-back, which would break
    /// every decimal Contains assertion and any cross-side byte comparison.
    /// </summary>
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

    /// <summary>A/B equivalence: normalized graph views must be byte-identical.</summary>
    public static void AssertImageGraphsEqual(TestContext ctx, string pathA, string pathB)
    {
        string textA = NormalizedImageGraphText(ctx, pathA);
        string textB = NormalizedImageGraphText(ctx, pathB);
        ctx.AssertTrue(textA == textB,
            $"A/B canonical IR mismatch between {pathA} and {pathB} (normalized graph views differ)");
    }

    /// <summary>
    /// A/B equivalence at full level: canvas, output, pipeline, sources and
    /// maps must all be byte-identical after cacheHash stripping.
    /// </summary>
    public static void AssertImageIRsEqual(TestContext ctx, string pathA, string pathB)
    {
        string textA = NormalizedImageIRText(ctx, pathA);
        string textB = NormalizedImageIRText(ctx, pathB);
        ctx.AssertTrue(textA == textB,
            $"A/B canonical IR mismatch between {pathA} and {pathB} (normalized full IR views differ)");
    }

    /// <summary>Asserts a command was refused (flag=false) with a specific error code.</summary>
    public static void AssertImageRefused(TestContext ctx, JsonNode response, string flag, string expectedCode, string note)
    {
        var body = response["response"] ?? response;
        ctx.AssertTrue(!(body[flag]?.GetValue<bool>() ?? true),
            $"{note}: expected the command to be refused (flag {flag}=false)");
        var code = body["errorCode"]?.GetValue<string>() ?? "";
        if (!string.IsNullOrEmpty(expectedCode))
        {
            ctx.AssertTrue(code == expectedCode,
                $"{note}: expected errorCode {expectedCode}, got '{code}'");
        }
    }
}
