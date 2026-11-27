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

using System.Text;
using ForgeMind.Speedy.Internal;

namespace ForgeMind.Speedy;

/// <summary>
/// Streaming one-shot pack builder for generated output. Bytes are appended to the .spk data
/// area as soon as a producer has them; only directory entries are kept in memory. The whole
/// Directory is committed once, so a large generated site never has to exist as loose files and
/// then be read back for packing. <see cref="TryRead"/> can read an uncommitted entry from the
/// same open writer, which lets a renderer read its own views without a second disk copy.
///
/// This is not the live <see cref="SpeedyPack"/> write path: no WAL and no write queue. A failed
/// build leaves a partial .spk; the caller must not treat it as finished until <see cref="Commit"/>
/// and the final read-only metadata check both succeed.
/// </summary>
public sealed class SpkPackBuilder : IDisposable
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    private readonly string _filePath;
    private readonly PackFileWriter _writer;
    private readonly Dictionary<string, DirectoryEntry> _entries = new(StringComparer.Ordinal);
    private bool _committed;
    private bool _disposed;

    private SpkPackBuilder(string filePath, PackFileWriter writer)
    {
        _filePath = filePath;
        _writer = writer;
    }

    /// <summary>Creates or truncates one .spk. The obsolete .wal is removed for a single-file artifact.</summary>
    public static SpkPackBuilder Create(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("SPK path is empty.", nameof(filePath));

        string? parent = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        string walPath = filePath + ".wal";
        if (File.Exists(walPath))
            File.Delete(walPath);

        return new SpkPackBuilder(filePath, PackFileWriter.Create(filePath));
    }

    /// <summary>Absolute path of the pack being built.</summary>
    public string FilePath => _filePath;

    /// <summary>Number of entries appended so far.</summary>
    public int EntryCount => _entries.Count;

    /// <summary>Uncompressed bytes appended so far.</summary>
    public long SourceBytes { get; private set; }

    /// <summary>Entry path and uncompressed length, for the final pack metadata check.</summary>
    public IReadOnlyList<(string Path, long Length)> EntryLengths =>
        _entries
            .Select(static pair => (pair.Key, (long)pair.Value.Length))
            .ToArray();

    /// <summary>Appends UTF-8 text with a content type derived from the entry extension.</summary>
    public void AddText(string entryPath, string content)
    {
        AddBytes(entryPath, Utf8NoBom.GetBytes(content));
    }

    /// <summary>Appends bytes with a content type derived from the entry extension.</summary>
    public void AddBytes(string entryPath, byte[] data)
    {
        AddEntry(entryPath, data, ContentTypeOf(entryPath));
    }

    /// <summary>Appends bytes with an explicit content type.</summary>
    public void AddEntry(string entryPath, byte[] data, string contentType)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (string.IsNullOrEmpty(contentType)) contentType = "raw";

        string normalized = PathNormalizer.Normalize(entryPath);

        if (normalized.Length == 0)
            throw new InvalidDataException($"Entry path is empty: {entryPath}");
        if (_entries.ContainsKey(normalized))
            throw new InvalidDataException($"Duplicate SPK entry path: {normalized}");

        _entries.Add(normalized, _writer.AppendEntry(normalized, data, contentType));
        SourceBytes += data.LongLength;
    }

    /// <summary>
    /// Reads an entry already appended to the open writer, including entries whose Directory has
    /// not been committed yet. Returns false when the path is not part of this build.
    /// </summary>
    public bool TryRead(string entryPath, out byte[] data)
    {
        string normalized = PathNormalizer.Normalize(entryPath);

        if (!_entries.TryGetValue(normalized, out DirectoryEntry? entry))
        {
            data = Array.Empty<byte>();
            return false;
        }

        data = _writer.ReadEntry(entry);
        return true;
    }

    /// <summary>Publishes the complete Directory and forces the pack to disk. Call exactly once.</summary>
    public SpkPackSummary Commit()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(SpkPackBuilder));
        if (_committed) throw new InvalidOperationException("The SPK directory has already been committed.");

        _writer.WriteDirectoryAndCommit(_entries);
        _writer.Flush();
        _committed = true;

        return new SpkPackSummary(
            _entries.Count,
            SourceBytes,
            new FileInfo(_filePath).Length,
            _filePath);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _writer.Dispose();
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
