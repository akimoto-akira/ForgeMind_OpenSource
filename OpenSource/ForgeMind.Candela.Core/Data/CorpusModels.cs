// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

namespace ForgeMind.Candela.Data;

/// <summary>
/// One parallel training record: a source-language segment and its accepted translation.
/// <para>The unit is a segment, not a whole document, because documents differ in length across
/// languages and the alignment is only trustworthy per paragraph. Segment ids are stable within a
/// document so a re-import can be diffed against the previous corpus tag.</para>
/// </summary>
public sealed class CorpusRecord
{
    /// <summary>Stable identifier: document path plus segment index, hashed by the importer.</summary>
    public string Id { get; set; } = "";

    /// <summary>Source document path, relative to the import root. Kept for traceability.</summary>
    public string Document { get; set; } = "";

    /// <summary>Index of the segment inside the document.</summary>
    public int Segment { get; set; }

    /// <summary>BCP-47-ish source language tag ("zh-CN", "en", "ja-JP").</summary>
    public string SourceLang { get; set; } = "";

    /// <summary>BCP-47-ish target language tag.</summary>
    public string TargetLang { get; set; } = "";

    /// <summary>Source segment text.</summary>
    public string Source { get; set; } = "";

    /// <summary>Accepted target segment text.</summary>
    public string Target { get; set; } = "";

    /// <summary>Where the pair came from: "doc-pair", "back-translation", "manual".</summary>
    public string Origin { get; set; } = "doc-pair";
}

/// <summary>Descriptor of one immutable corpus shard file.</summary>
public sealed class CorpusShard
{
    /// <summary>File name inside the shard directory.</summary>
    public string File { get; set; } = "";

    /// <summary>Records written to this shard.</summary>
    public int Records { get; set; }

    /// <summary>Creation time of the shard, ISO-8601.</summary>
    public string CreatedAt { get; set; } = "";

    /// <summary>Language pairs present in the shard, as "src&gt;tgt".</summary>
    public List<string> Pairs { get; set; } = [];
}

/// <summary>
/// Corpus manifest. One manifest per data root; the corpus tag is the version label the model
/// package records, so a deployed model can always be traced back to the exact data it saw.
/// </summary>
public sealed class CorpusManifest
{
    /// <summary>In-memory file format version.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Current corpus tag ("v1", "v2-backtranslation"). Shards keep their own tags.</summary>
    public string Tag { get; set; } = "";

    /// <summary>All tags this corpus has produced, oldest first.</summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>Languages seen across all shards.</summary>
    public List<string> Languages { get; set; } = [];

    /// <summary>Shard files, append order preserved.</summary>
    public List<CorpusShard> Shards { get; set; } = [];

    /// <summary>Total record count across shards.</summary>
    public int RecordCount { get; set; }

    /// <summary>Manifest creation time, ISO-8601.</summary>
    public string CreatedAt { get; set; } = "";

    /// <summary>Last append time, ISO-8601.</summary>
    public string UpdatedAt { get; set; } = "";
}
