// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text;
using System.Text.Json;

namespace ForgeMind.Candela.Data;

/// <summary>
/// Append-only parallel-corpus store.
/// <para>Layout under the data root (which lives outside the repository, see the trainer's README):
/// <c>corpus.json</c> plus <c>shards/shard-NNNN.jsonl</c>. A shard is written once and never edited,
/// so a disputed batch can be dropped by removing its shard and its manifest entry without touching
/// any other batch, and every model version can point at the exact shards it consumed.</para>
/// <para>The manifest is rewritten atomically (temp file plus replace) because a half-written corpus
/// manifest would make the whole data root unreadable.</para>
/// </summary>
public sealed class CorpusStore
{
    private const string ManifestFileName = "corpus.json";
    private const string ShardDirectory = "shards";

    private readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    // Records are stored one per line, so the record writer must never indent: an indented record
    // would span several lines and the shard would no longer be line-delimited JSON.
    private readonly JsonSerializerOptions _jsonLine = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private readonly string _root;

    private CorpusStore(string root, CorpusManifest manifest)
    {
        _root = root;
        Manifest = manifest;
    }

    /// <summary>The loaded manifest; mutated through <see cref="Append"/> only.</summary>
    public CorpusManifest Manifest { get; }

    /// <summary>Creates a new data root, or throws when one already exists.</summary>
    public static CorpusStore Create(string root, string tag)
    {
        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
            throw new IOException($"Corpus root is not empty: {root}");

        Directory.CreateDirectory(Path.Combine(root, ShardDirectory));

        var manifest = new CorpusManifest
        {
            Version = 1,
            Tag = tag,
            Tags = [tag],
            CreatedAt = DateTimeOffset.UtcNow.ToString("o"),
            UpdatedAt = DateTimeOffset.UtcNow.ToString("o")
        };

        var store = new CorpusStore(root, manifest);
        store.SaveManifest();
        return store;
    }

    /// <summary>Opens an existing data root.</summary>
    public static CorpusStore Open(string root)
    {
        string path = Path.Combine(root, ManifestFileName);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Corpus manifest not found: {path}", path);

        string json = File.ReadAllText(path, Encoding.UTF8);
        CorpusManifest? manifest = JsonSerializer.Deserialize<CorpusManifest>(json, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });

        if (manifest == null)
            throw new InvalidDataException($"Corpus manifest is empty or malformed: {path}");

        return new CorpusStore(root, manifest);
    }

    /// <summary>
    /// Appends a batch as a new immutable shard. Empty batches are rejected rather than writing an
    /// empty shard, because an empty shard would still change the shard count downstream code relies on.
    /// </summary>
    public CorpusShard Append(IReadOnlyList<CorpusRecord> records)
    {
        if (records.Count == 0)
            throw new ArgumentException("Refusing to append an empty batch", nameof(records));

        Directory.CreateDirectory(Path.Combine(_root, ShardDirectory));

        string fileName = $"shard-{Manifest.Shards.Count:D4}.jsonl";
        string filePath = Path.Combine(_root, ShardDirectory, fileName);

        var pairs = new HashSet<string>(StringComparer.Ordinal);
        var languages = new HashSet<string>(StringComparer.Ordinal);

        var builder = new StringBuilder(records.Count * 256);
        foreach (CorpusRecord record in records)
        {
            builder.Append(JsonSerializer.Serialize(record, _jsonLine));
            builder.Append('\n');

            if (!string.IsNullOrEmpty(record.SourceLang))
                languages.Add(record.SourceLang);
            if (!string.IsNullOrEmpty(record.TargetLang))
                languages.Add(record.TargetLang);

            pairs.Add($"{record.SourceLang}>{record.TargetLang}");
        }

        File.WriteAllText(filePath, builder.ToString(), new UTF8Encoding(false));

        var shard = new CorpusShard
        {
            File = fileName,
            Records = records.Count,
            CreatedAt = DateTimeOffset.UtcNow.ToString("o"),
            Pairs = pairs.OrderBy(p => p, StringComparer.Ordinal).ToList()
        };

        Manifest.Shards.Add(shard);
        Manifest.RecordCount += records.Count;

        foreach (string language in languages)
        {
            if (!Manifest.Languages.Contains(language))
                Manifest.Languages.Add(language);
        }

        Manifest.UpdatedAt = DateTimeOffset.UtcNow.ToString("o");
        SaveManifest();

        return shard;
    }

    /// <summary>Streams every record in shard order; a corrupt line aborts rather than being skipped.</summary>
    public IEnumerable<CorpusRecord> EnumerateRecords()
    {
        foreach (CorpusShard shard in Manifest.Shards)
        {
            string filePath = Path.Combine(_root, ShardDirectory, shard.File);
            if (!File.Exists(filePath))
                throw new FileNotFoundException($"Corpus shard listed in manifest is missing: {filePath}", filePath);

            foreach (string line in File.ReadLines(filePath, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                CorpusRecord? record = JsonSerializer.Deserialize<CorpusRecord>(line, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                if (record == null)
                    throw new InvalidDataException($"Corpus shard contains an unreadable line: {filePath}");

                yield return record;
            }
        }
    }

    /// <summary>
    /// Opens the store for the given root, creating it with <paramref name="createTag"/> when absent.
    /// Used by the importer so a first import does not need a separate create step.
    /// </summary>
    public static CorpusStore OpenOrCreate(string root, string createTag) =>
        File.Exists(Path.Combine(root, ManifestFileName)) ? Open(root) : Create(root, createTag);

    /// <summary>Adds a new tag to the manifest without appending data (used when a batch is imported under a new label).</summary>
    public void AddTag(string tag)
    {
        if (Manifest.Tags.Contains(tag))
            return;

        Manifest.Tags.Add(tag);
        Manifest.Tag = tag;
        Manifest.UpdatedAt = DateTimeOffset.UtcNow.ToString("o");
        SaveManifest();
    }

    private void SaveManifest()
    {
        string target = Path.Combine(_root, ManifestFileName);
        string temp = target + ".tmp";

        File.WriteAllText(temp, JsonSerializer.Serialize(Manifest, _json), new UTF8Encoding(false));

        if (File.Exists(target))
            File.Replace(temp, target, null);
        else
            File.Move(temp, target);
    }
}
