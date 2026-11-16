// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text;
using System.Text.Json;

namespace ForgeMind.Candela.Data;

/// <summary>
/// What a context package declares about itself. The context length is part of the contract because
/// it decides which inputs can be represented at all: a tree built for a thousand characters refuses
/// a longer request outright, so the runtime must read the same number the builder used.
/// </summary>
public sealed class ContextManifest
{
    /// <summary>Package format marker; anything else is a different kind of model.</summary>
    public string Format { get; set; } = "candela-context-tree";

    /// <summary>Format revision.</summary>
    public int FormatVersion { get; set; } = 1;

    /// <summary>Model family name.</summary>
    public string Name { get; set; } = "Candela";

    /// <summary>Package version stamped by the builder.</summary>
    public string Version { get; set; } = "";

    /// <summary>Corpus tag, so a shipped tree traces back to the data it saw.</summary>
    public string CorpusTag { get; set; } = "";

    /// <summary>Unit the tree is addressed by. Code units, not bytes and not code points.</summary>
    public string Alphabet { get; set; } = "utf16-code-unit";

    /// <summary>Longest representable input, in characters.</summary>
    public int ContextLength { get; set; }

    /// <summary>Records stored in the tree.</summary>
    public int Records { get; set; }

    /// <summary>Records refused because they exceed the context length.</summary>
    public int Skipped { get; set; }

    /// <summary>Nodes after path compression.</summary>
    public int Nodes { get; set; }

    /// <summary>Edges after path compression.</summary>
    public int Edges { get; set; }

    /// <summary>Characters held in edge labels.</summary>
    public long StoredCharacters { get; set; }

    /// <summary>Deepest record, in characters.</summary>
    public int MaxDepth { get; set; }

    /// <summary>Tree file name inside the package directory.</summary>
    public string TreeFile { get; set; } = "tree.bin";

    /// <summary>Tree file size in bytes, filled in when the package is written.</summary>
    public long TreeBytes { get; set; }

    /// <summary>Creation time, ISO-8601.</summary>
    public string CreatedAt { get; set; } = "";
}

/// <summary>
/// A deterministic model package: one manifest plus one tree file. Nothing else is needed to answer
/// from it — no vocabulary, no weights, no quantization.
/// </summary>
public static class ContextPackage
{
    /// <summary>Manifest file name inside the package directory.</summary>
    public const string ManifestFileName = "candela.context.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    /// <summary>Writes the tree and a manifest that describes it, then fills the size fields in.</summary>
    public static void Write(string directory, ContextManifest manifest, ContextTree tree)
    {
        Directory.CreateDirectory(directory);

        string treePath = Path.Combine(directory, manifest.TreeFile);
        tree.Save(treePath);

        manifest.ContextLength = tree.ContextLength;
        manifest.Records = tree.RecordCount;
        manifest.Skipped = tree.SkippedCount;
        manifest.Nodes = tree.NodeCount;
        manifest.Edges = tree.EdgeCount;
        manifest.StoredCharacters = tree.StoredCharacters;
        manifest.MaxDepth = tree.MaxDepth;
        manifest.TreeBytes = new FileInfo(treePath).Length;
        manifest.CreatedAt = DateTimeOffset.UtcNow.ToString("o");

        File.WriteAllText(
            Path.Combine(directory, ManifestFileName),
            JsonSerializer.Serialize(manifest, JsonOptions),
            new UTF8Encoding(false));
    }

    /// <summary>
    /// Opens a package the way the runtime does, and refuses one whose manifest and tree disagree.
    /// A tree read with the wrong context length would answer a different set of inputs than the one
    /// it was built for, silently.
    /// </summary>
    public static ContextTree Open(string directory, out ContextManifest manifest)
    {
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"package directory not found: {directory}");

        string manifestPath = Path.Combine(directory, ManifestFileName);
        if (!File.Exists(manifestPath))
            throw new FileNotFoundException($"manifest not found at the configured path: {manifestPath}", manifestPath);

        manifest = JsonSerializer.Deserialize<ContextManifest>(
            File.ReadAllText(manifestPath, Encoding.UTF8), JsonOptions)
            ?? throw new InvalidDataException($"{manifestPath}: manifest is empty");

        if (manifest.Format != "candela-context-tree")
            throw new InvalidDataException($"{manifestPath}: unexpected format '{manifest.Format}'");
        if (manifest.FormatVersion != 1)
            throw new InvalidDataException($"{manifestPath}: unsupported format version {manifest.FormatVersion}");

        ContextTree tree = ContextTree.Load(Path.Combine(directory, manifest.TreeFile));

        if (tree.ContextLength != manifest.ContextLength)
            throw new InvalidDataException(
                $"{manifestPath}: context length {manifest.ContextLength} does not match the tree ({tree.ContextLength})");
        if (tree.RecordCount != manifest.Records)
            throw new InvalidDataException(
                $"{manifestPath}: record count {manifest.Records} does not match the tree ({tree.RecordCount})");

        return tree;
    }
}
