// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using ForgeMind.Candela.Model;
using ForgeMind.Candela.Runtime;
using ForgeMind.Candela.Text;
using ForgeMindServer.Compat;

namespace ForgeMind.Candela;

/// <summary>
/// Local model entry point for the host ("candela" tool).
/// <para>Three actions, deliberately separated by how much they depend on the payload:
/// <c>inspect</c> and <c>tokenize</c> work as soon as a package directory exists, while
/// <c>translate</c> needs the generation kernel. Reporting that split explicitly is the point —
/// a translate call that returned plausible-looking text without a loaded kernel would be
/// indistinguishable from a working model and would poison every downstream evaluation.</para>
/// </summary>
public sealed class CandelaTool : ITool
{
    /// <summary>Upper bound of ids echoed back per tokenize call; the full sequence is only counted.</summary>
    private const int MaxEchoTokens = 32;

    private readonly string _pluginDirectory;
    private readonly string _hostDirectory;
    private readonly ILogger? _logger;

    public CandelaTool(string pluginDirectory, string hostDirectory, ILogger? logger)
    {
        _pluginDirectory = pluginDirectory;
        _hostDirectory = hostDirectory;
        _logger = logger;
    }

    public string Name => "candela";

    public string Description =>
        "Candela local translation model (CPU only, shipped with the product). " +
        "Actions: 'inspect' (report the deployed package, tokenizer size and selected CPU kernel), " +
        "'tokenize' (encode text with the package tokenizer and verify the round-trip, requires 'text'), " +
        "'translate' (translate 'text' from 'sourceLang' to 'targetLang'; requires the generation kernel). " +
        "No model package is downloaded or fetched from the network — the tool only reads the directory " +
        "deployed next to the plugin.";

    public string GetDisplayName() => "Candela Translator";

    public Dictionary<string, object> GetParameterSchema()
    {
        return new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["action"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "The action to perform: inspect, tokenize, translate",
                    ["enum"] = new[] { "inspect", "tokenize", "translate" }
                },
                ["text"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "tokenize / translate: the text to process"
                },
                ["sourceLang"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "translate: source language tag, e.g. 'zh-CN', 'en', 'ja-JP'"
                },
                ["targetLang"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "translate: target language tag"
                },
                ["packageDir"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Optional: explicit package directory override for all actions"
                }
            },
            ["required"] = new[] { "action" }
        };
    }

    public ToolResult Execute(Guid callerId, Dictionary<string, object> parameters)
    {
        if (!parameters.TryGetValue("action", out object? actionObject))
            return ToolResult.Failed("Missing 'action' parameter");

        string action = actionObject?.ToString()?.ToLowerInvariant() ?? "";
        string? packageDirOverride = parameters.TryGetValue("packageDir", out object? dirObject)
            ? dirObject?.ToString()
            : null;

        CpuBackend backend = CpuFeatures.Detect();

        CandelaPackage? package;
        string? packageError;
        try
        {
            package = ResolvePackage(packageDirOverride);
            packageError = null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            package = null;
            packageError = ex.Message;
        }

        return action switch
        {
            "inspect" => Inspect(package, packageError, backend, packageDirOverride),
            "tokenize" => Tokenize(package, packageError, parameters),
            "translate" => Translate(package, packageError, parameters),
            _ => ToolResult.Failed($"Unknown action: {action}")
        };
    }

    // ---------- actions ----------

    private ToolResult Inspect(CandelaPackage? package, string? packageError, CpuBackend backend,
        string? packageDirOverride)
    {
        if (package == null)
        {
            return ToolResult.Failed(
                "No Candela model package is deployed - expected " + CandelaPackage.ManifestFileName +
                " in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory" +
                (packageError != null ? $" (last load error: {packageError})" : ""),
                new
                {
                    modelPresent = false,
                    searchedPackageOverride = packageDirOverride,
                    cpuBackend = CpuFeatures.Describe(backend)
                });
        }

        return ToolResult.Successful(
            $"Candela {package.Manifest.Version} present (corpus {package.Manifest.CorpusTag}, {package.Manifest.Quantization.ToTag()})",
            new
            {
                modelPresent = true,
                packageDirectory = package.DirectoryPath,
                name = package.Manifest.Name,
                version = package.Manifest.Version,
                corpusTag = package.Manifest.CorpusTag,
                languages = package.Manifest.Languages,
                quantization = package.Manifest.Quantization.ToTag(),
                architecture = new
                {
                    hiddenSize = package.Manifest.Architecture.HiddenSize,
                    layers = package.Manifest.Architecture.Layers,
                    heads = package.Manifest.Architecture.Heads,
                    vocabSize = package.Manifest.Architecture.VocabSize,
                    maxSequence = package.Manifest.Architecture.MaxSequence
                },
                tokenizer = new
                {
                    vocabSize = package.Tokenizer.VocabSize,
                    mergeCount = package.Tokenizer.MergeCount,
                    specials = package.Tokenizer.Specials
                },
                weightsBytes = package.WeightsBytes,
                cpuBackend = CpuFeatures.Describe(backend),
                floatLanes = CpuFeatures.FloatLanes(backend)
            });
    }

    private ToolResult Tokenize(CandelaPackage? package, string? packageError,
        Dictionary<string, object> parameters)
    {
        string text = GetString(parameters, "text");

        if (package == null)
        {
            return ToolResult.Failed(
                "No Candela model package is deployed, so no tokenizer is available" +
                (packageError != null ? $": {packageError}" : ""),
                new { modelPresent = false });
        }

        BpeTokenizer tokenizer = package.Tokenizer;
        int[] ids = tokenizer.Encode(text);
        string roundTrip = tokenizer.Decode(ids);

        var data = new
        {
            modelPresent = true,
            characters = text.Length,
            tokenCount = ids.Length,
            tokensPerCharacter = text.Length == 0 ? 0d : (double)ids.Length / text.Length,
            unknownTokens = tokenizer.CountUnknown(ids),
            roundTripExact = roundTrip == text,
            decodedBytes = tokenizer.DecodeBytes(ids).Sum(b => b.Length),
            firstTokens = ids.Take(MaxEchoTokens).ToArray()
        };

        if (roundTrip != text)
        {
            // A non-exact round-trip means the tokenizer is lossy; that invalidates every downstream
            // count, so it is reported as a failure instead of a note.
            return ToolResult.Failed(
                "Tokenizer round-trip is not lossless for this input", data);
        }

        return ToolResult.Successful(
            $"Tokenized {text.Length} characters into {ids.Length} tokens", data);
    }

    private ToolResult Translate(CandelaPackage? package, string? packageError,
        Dictionary<string, object> parameters)
    {
        string text = GetString(parameters, "text");

        if (package == null)
        {
            return ToolResult.Failed(
                "No Candela model package is deployed - translation is unavailable" +
                (packageError != null ? $": {packageError}" : ""),
                new { modelPresent = false });
        }

        string sourceLang = GetString(parameters, "sourceLang");
        string targetLang = GetString(parameters, "targetLang");

        if (string.IsNullOrWhiteSpace(text))
            return ToolResult.Failed("Missing 'text' parameter");

        if (string.IsNullOrWhiteSpace(sourceLang) || string.IsNullOrWhiteSpace(targetLang))
            return ToolResult.Failed("Missing 'sourceLang' or 'targetLang' parameter");

        // The package is present, but this build carries no generation kernel: the encoder/decoder
        // forward pass and beam search are not implemented yet. Returning an explicit failure here
        // keeps the absence visible to the caller instead of emitting invented text.
        int[] ids = package.Tokenizer.Encode(text);

        return ToolResult.Failed(
            "Candela generation kernel is not available in this build - the package loads and tokenizes, " +
            "but no encoder/decoder forward pass is wired yet",
            new
            {
                modelPresent = true,
                generationImplemented = false,
                sourceLang,
                targetLang,
                tokenCount = ids.Length,
                supportedLanguages = package.Manifest.Languages
            });
    }

    // ---------- helpers ----------

    /// <summary>
    /// Resolves the package directory in priority order: explicit override, environment variable,
    /// then the conventional sub-directories next to the plugin DLL.
    /// </summary>
    private CandelaPackage ResolvePackage(string? packageDirOverride)
    {
        if (!string.IsNullOrWhiteSpace(packageDirOverride))
            return CandelaPackage.Open(packageDirOverride!);

        string? envDir = Environment.GetEnvironmentVariable("CANDELA_MODEL_DIR");
        if (!string.IsNullOrWhiteSpace(envDir))
            return CandelaPackage.Open(envDir!);

        CandelaPackage? package = CandelaPackage.FindFirst(
            Path.Combine(_pluginDirectory, "Candela"),
            Path.Combine(_pluginDirectory, "Models", "Candela"),
            Path.Combine(_hostDirectory, "Candela"));

        if (package == null)
        {
            string where = string.Join(", ", new[]
            {
                Path.Combine(_pluginDirectory, "Candela"),
                Path.Combine(_pluginDirectory, "Models", "Candela"),
                Path.Combine(_hostDirectory, "Candela")
            });
            throw new FileNotFoundException($"No model package found in: {where}");
        }

        return package;
    }

    private static string GetString(Dictionary<string, object> parameters, string key) =>
        parameters.TryGetValue(key, out object? value) ? value?.ToString() ?? "" : "";
}
