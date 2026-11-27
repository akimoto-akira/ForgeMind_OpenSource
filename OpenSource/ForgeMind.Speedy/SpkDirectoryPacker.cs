// Copyright (c) 2026 Hoshino Kennji
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.IO;
using ForgeMind.Speedy.Internal;

namespace ForgeMind.Speedy;

/// <summary>
/// One-shot pack builder for a finished directory tree. Unlike <see cref="SpeedyPack"/>, this path
/// has no WAL and no write queue: it appends each source file to the data area, keeps only the
/// directory entries in memory, and commits the whole Directory exactly once at the end. That
/// matters for generated-site trees with hundreds of thousands of small files: committing after
/// every page would rewrite the growing Directory over and over.
///
/// The source files are read one at a time, so peak memory is one file plus the Directory map.
/// Crash safety is intentionally weaker than the live pack: a failed build leaves a partial .spk,
/// and the caller must not delete its sources until it has verified the finished pack.
/// </summary>
public static class SpkDirectoryPacker
{
    /// <summary>
    /// Packs every file in <paramref name="sourceFiles"/> into one new .spk. Entry paths are
    /// relative to <paramref name="sourceRoot"/> and normalized by the SPK path rules.
    /// </summary>
    public static SpkPackSummary PackFiles(
        string spkPath,
        string sourceRoot,
        IReadOnlyList<string> sourceFiles)
    {
        if (string.IsNullOrWhiteSpace(spkPath))
            throw new ArgumentException("SPK path is empty.", nameof(spkPath));
        if (string.IsNullOrWhiteSpace(sourceRoot))
            throw new ArgumentException("Source root is empty.", nameof(sourceRoot));
        if (sourceFiles is null || sourceFiles.Count == 0)
            throw new ArgumentException("No source files to pack.", nameof(sourceFiles));

        string? parent = Path.GetDirectoryName(spkPath);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        // A previous live-pack run may have left a WAL beside the output. The one-shot packer
        // never uses it, and leaving it would keep the artifact from being a single file.
        string walPath = spkPath + ".wal";
        if (File.Exists(walPath))
            File.Delete(walPath);

        Dictionary<string, DirectoryEntry> entries = new(StringComparer.Ordinal);
        long totalBytes = 0;

        using (PackFileWriter writer = PackFileWriter.Create(spkPath))
        {
            foreach (string sourceFile in sourceFiles)
            {
                if (!File.Exists(sourceFile))
                    throw new FileNotFoundException("Pack source file is missing.", sourceFile);

                string relative = Path.GetRelativePath(sourceRoot, sourceFile);
                string entryPath = PathNormalizer.Normalize(relative);

                if (entryPath.Length == 0)
                    throw new InvalidDataException($"Source file has no relative entry path: {sourceFile}");
                if (entries.ContainsKey(entryPath))
                    throw new InvalidDataException($"Duplicate SPK entry path: {entryPath}");

                byte[] data = File.ReadAllBytes(sourceFile);
                entries.Add(
                    entryPath,
                    writer.AppendEntry(entryPath, data, ContentTypeOf(sourceFile)));
                totalBytes += data.LongLength;
            }

            writer.WriteDirectoryAndCommit(entries);
            writer.Flush();
        }

        return new SpkPackSummary(
            entries.Count,
            totalBytes,
            new FileInfo(spkPath).Length,
            spkPath);
    }

    private static string ContentTypeOf(string path)
    {
        string extension = Path.GetExtension(path);

        if (extension.Equals(".json", StringComparison.OrdinalIgnoreCase))
            return "json";

        if (extension.Equals(".html", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".css", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".js", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".md", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".txt", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".xml", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".svg", StringComparison.OrdinalIgnoreCase))
            return "text";

        return "raw";
    }
}

/// <summary>Result of one <see cref="SpkDirectoryPacker"/> build.</summary>
public sealed record SpkPackSummary(
    int EntryCount,
    long SourceBytes,
    long FileBytes,
    string FilePath);
