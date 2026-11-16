// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

namespace ForgeMindServer.Engine;

/// <summary>
/// Engine kind. The host uniformly discovers and registers these; plugins consume them read-only.
/// Only Unreal is currently implemented; Unity / Godot are placeholders for future expansion.
/// </summary>
public enum EngineKind
{
    Unreal,
    Unity,
    Godot
}

/// <summary>
/// Describes an engine installation (read-only, computed by the host for plugins).
/// <see cref="Root"/> is the engine installation root (for UE, e.g. <c>D:\UE_5.4</c>);
/// plugins use it to compose UBT / Editor / UAT paths.
/// </summary>
/// <param name="Kind">Engine kind.</param>
/// <param name="Root">Engine installation root directory.</param>
/// <param name="Version">Resolved version number.</param>
/// <param name="IsSourceBuild">True if a source build (associated via registry GUID), false for a launcher binary install.</param>
/// <param name="IsCompatible">Whether the host considers this compatible with the current Core release.</param>
public record EngineDescriptor(
    EngineKind Kind,
    string Root,
    Version Version,
    bool IsSourceBuild,
    bool IsCompatible);

/// <summary>
/// Information about the currently open / target project (read-only, computed by the host for plugins).
/// UE-specific fields (<see cref="HasCompiler"/> / <see cref="HasCompanionPlugin"/>) are ignored by other engines.
/// </summary>
/// <param name="Path">Project directory or .uproject path.</param>
/// <param name="Engine">Engine kind the project targets.</param>
/// <param name="EngineVersion">Engine version string (e.g. "5.4" or a source-build GUID).</param>
/// <param name="HasCompiler">Whether a C++ compiler is available (C++ projects).</param>
/// <param name="HasCompanionPlugin">Whether the ForgeMind companion plugin is installed (Bridge online capability).</param>
public record ProjectInfo(
    string Path,
    EngineKind Engine,
    string EngineVersion,
    bool HasCompiler,
    bool HasCompanionPlugin);

/// <summary>
/// Engine version: one enum value per supported engine version.
/// <para>Purpose: inside a plugin, routes to the engine-specific logic via a version <c>switch</c> — there are
/// no per-engine files, and no per-engine tool/plugin registrations. Tool classes keep engine-agnostic names
/// (project / build / editor / launch / engine / switch_version / knowledge); version-specific behavior is
/// dispatched uniformly inside the class using this enum.</para>
/// <para>Granularity: UE is broken down to individual versions (<c>UE_5_0</c> ~ <c>UE_5_8</c>).
/// Unity and Godot are not yet implemented and are therefore not listed; <b>when they land, they will be
/// added at exactly the same granularity as UE</b>, i.e. broken down to individual versions
/// (e.g. <c>Unity_2021</c> / <c>Unity_2022</c>, <c>Godot_4_0</c> / <c>Godot_4_1</c>), not as a single
/// engine-level placeholder.</para>
/// <para><b>The Universal bucket is not a value of this enum</b>: it is a separate concept — any concrete
/// version can match it — so querying a version always hits the range of [that version's bucket + the
/// universal bucket]. See <see cref="EngineVersions.UniversalBucket"/>.</para>
/// <para>Three steps to add a newly supported version: ① append an enum value here; ② add a mapping in
/// <see cref="EngineVersions.Parse"/>; ③ add the corresponding branch in the plugin's switch
/// (fall through to default when the version has no special logic).</para>
/// </summary>
public enum EngineVersion
{
    UE_5_0,
    UE_5_1,
    UE_5_2,
    UE_5_3,
    UE_5_4,
    UE_5_5,
    UE_5_6,
    UE_5_7,
    UE_5_8
}

/// <summary>
/// Parse and display helpers for <see cref="EngineVersion"/>.
/// <para>Parsing is only responsible for "recognizing" a version; tools always keep the original version
/// string internally, so an unlisted new version (parsed as <see langword="null"/>) does not cause feature
/// loss — the switch simply falls through to the default branch and keeps working using the original
/// bucket name.</para>
/// </summary>
public static class EngineVersions
{
    /// <summary>
    /// Universal bucket name: content that applies to all versions. <b>It is not an enum value</b> —
    /// any concrete version matches it, so querying a version always hits the range of
    /// [that version's bucket + universal bucket].
    /// </summary>
    public const string UniversalBucket = "universal";

    /// <summary>
    /// Engine-wide universal bucket: content that holds for every version <b>of Unreal Engine</b> but not
    /// for other engines ForgeMind may serve later. A version query covers
    /// [ue-5.4 → ue-universal → universal], the two universals being the inner and the outer layer.
    /// <para>Engine-prefixed on purpose: a future engine's own universal layer (e.g. "unity-universal")
    /// must not be swept up by UE queries. <see cref="UniversalBucket"/> stays engine-neutral because the
    /// outer layer really is shared by every engine.</para>
    /// </summary>
    public const string UeUniversalBucket = "ue-universal";

    /// <summary>Enum value name → enum ("UE_5_4", case-insensitive) — used for public parameters.</summary>
    private static readonly Dictionary<string, EngineVersion> ByName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["UE_5_0"] = EngineVersion.UE_5_0,
        ["UE_5_1"] = EngineVersion.UE_5_1,
        ["UE_5_2"] = EngineVersion.UE_5_2,
        ["UE_5_3"] = EngineVersion.UE_5_3,
        ["UE_5_4"] = EngineVersion.UE_5_4,
        ["UE_5_5"] = EngineVersion.UE_5_5,
        ["UE_5_6"] = EngineVersion.UE_5_6,
        ["UE_5_7"] = EngineVersion.UE_5_7,
        ["UE_5_8"] = EngineVersion.UE_5_8
    };

    /// <summary>Version number → enum ("5.4") — used for .uproject's EngineAssociation.</summary>
    private static readonly Dictionary<string, EngineVersion> ByNumber = new(StringComparer.Ordinal)
    {
        ["5.0"] = EngineVersion.UE_5_0,
        ["5.1"] = EngineVersion.UE_5_1,
        ["5.2"] = EngineVersion.UE_5_2,
        ["5.3"] = EngineVersion.UE_5_3,
        ["5.4"] = EngineVersion.UE_5_4,
        ["5.5"] = EngineVersion.UE_5_5,
        ["5.6"] = EngineVersion.UE_5_6,
        ["5.7"] = EngineVersion.UE_5_7,
        ["5.8"] = EngineVersion.UE_5_8
    };

    /// <summary>
    /// Parses a version in <b>enum value name</b> form ("UE_5_4").
    /// <para>Public parameters (e.g. the <c>engineVersion</c> argument of the knowledge tool) <b>only accept
    /// this form</b>; version-number forms like "5.4" are considered invalid and return
    /// <see langword="null"/>. "universal" is the universal bucket, not a concrete version, also returns
    /// null.</para>
    /// </summary>
    public static EngineVersion? Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        string text = raw.Trim();

        // The universal bucket is not a concrete version
        if (string.Equals(text, UniversalBucket, StringComparison.OrdinalIgnoreCase))
            return null;

        return ByName.TryGetValue(text, out EngineVersion version) ? version : null;
    }

    /// <summary>
    /// Parses a version from .uproject's EngineAssociation: "5.4" / "5.4.1" → <c>UE_5_4</c>;
    /// direct enum value names ("UE_5_4") are also accepted.
    /// <para>GUID-form associations (source builds) and as-yet-unlisted versions return
    /// <see langword="null"/>.</para>
    /// </summary>
    public static EngineVersion? FromAssociation(string? association)
    {
        if (string.IsNullOrWhiteSpace(association))
            return null;

        string text = association.Trim();

        if (string.Equals(text, UniversalBucket, StringComparison.OrdinalIgnoreCase))
            return null;

        // GUID-form EngineAssociation (source build) has no version number
        if (Guid.TryParse(text, out _))
            return null;

        // Already written as an enum value name
        if (ByName.TryGetValue(text, out EngineVersion byName))
            return byName;

        // "major.minor(.patch)" → normalize to "major.minor"
        string[] parts = text.Split('.');
        if (parts.Length >= 2 && int.TryParse(parts[0], out _) && int.TryParse(parts[1], out _))
        {
            string bucket = parts[0] + "." + parts[1];
            return ByNumber.TryGetValue(bucket, out EngineVersion byNumber) ? byNumber : null;
        }

        return null;
    }

    /// <summary>
    /// Enum value → version bucket tag, in engine-prefixed "ue-5.4" form.
    /// <para><b>Why the prefix:</b> once ForgeMind serves more than one engine, bare version numbers
    /// collide — a future "2022" for Unity would be indistinguishable from a UE bucket. The engine
    /// prefix keeps every bucket globally unique, and it is also the only form
    /// <see cref="IsValidBucketName"/> has to accept (no '/' allowed, so nesting is not an option).</para>
    /// <para><b>Why the number and not the enum name:</b> an earlier revision tagged buckets with
    /// "UE_5_4" while the directories on disk were named "5.4"; every version bucket silently resolved
    /// to a path that did not exist, so queries fell through to universal and version-specific entries
    /// were unreachable. Emitting the number here keeps code and directory naming identical by
    /// construction.</para>
    /// </summary>
    public static string ToBucket(EngineVersion version) => "ue-" + ToVersionNumber(version);

    /// <summary>Enum value → the "major.minor" number it stands for ("UE_5_4" → "5.4").</summary>
    public static string ToVersionNumber(EngineVersion version) =>
        version switch
        {
            EngineVersion.UE_5_0 => "5.0",
            EngineVersion.UE_5_1 => "5.1",
            EngineVersion.UE_5_2 => "5.2",
            EngineVersion.UE_5_3 => "5.3",
            EngineVersion.UE_5_4 => "5.4",
            EngineVersion.UE_5_5 => "5.5",
            EngineVersion.UE_5_6 => "5.6",
            EngineVersion.UE_5_7 => "5.7",
            EngineVersion.UE_5_8 => "5.8",
            _ => throw new ArgumentOutOfRangeException(
                nameof(version), version, "Unmapped engine version - add it to EngineVersion and ByBucket")
        };

    /// <summary>
    /// Parses a bucket tag in engine-prefixed "ue-5.4" form.
    /// <para>Separate from <see cref="Parse"/> on purpose: <see cref="Parse"/> serves public parameters and
    /// accepts only the enum name ("UE_5_4"), while this one takes the on-disk tag. Internal routing
    /// resolves a bucket first and then needs to map it back onto a version. Universal layers
    /// ("universal" / "ue-universal") are not concrete versions and return <see langword="null"/>.</para>
    /// </summary>
    public static EngineVersion? ParseBucket(string? bucket)
    {
        if (string.IsNullOrWhiteSpace(bucket))
            return null;

        string text = bucket.Trim();

        if (!text.StartsWith("ue-", StringComparison.OrdinalIgnoreCase))
            return null;

        // "ue-universal" lands here with "universal", which ByNumber does not contain
        return ByNumber.TryGetValue(text.Substring(3), out EngineVersion version) ? version : null;
    }

    /// <summary>
    /// The buckets a query must cover, <b>narrowest first</b>.
    /// <para>The order carries meaning: callers dedupe by entry id while walking the list and keep the
    /// first hit, so narrowest-first is what makes a version-specific entry shadow the engine-wide one,
    /// which in turn shadows the global one. Reversing this list would silently invert precedence.</para>
    /// <para>Narrow contains wide, never the other way round: a version sees all three layers, the
    /// engine-wide layer sees itself plus the global one, and an explicit "universal" query sees only
    /// the global layer — asking for the outermost scope must not drag the engine-wide layer in.</para>
    /// </summary>
    public static IReadOnlyList<string> ScopeBuckets(string? bucket)
    {
        if (string.IsNullOrWhiteSpace(bucket))
            return new[] { UniversalBucket };

        string trimmed = bucket.Trim();

        // Outermost layer: nothing sits above it
        if (string.Equals(trimmed, UniversalBucket, StringComparison.OrdinalIgnoreCase))
            return new[] { UniversalBucket };

        // Engine-wide layer still sits inside the global one
        if (string.Equals(trimmed, UeUniversalBucket, StringComparison.OrdinalIgnoreCase))
            return new[] { UeUniversalBucket, UniversalBucket };

        return new[] { trimmed, UeUniversalBucket, UniversalBucket };
    }

    /// <summary>
    /// Validates a bucket name / entry id: only letters, digits, underscore, hyphen, and dot are allowed
    /// (prevents path traversal). Moved up from the former UeVersion.IsValidId as the version bucket structure
    /// was simplified.
    /// </summary>
    public static bool IsValidBucketName(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return false;

        foreach (char c in value)
        {
            if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.'))
                return false;
        }

        return value != "." && value != "..";
    }
}
