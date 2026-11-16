// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ForgeMind.Candela.Text;

/// <summary>
/// Byte-level byte-pair-encoding tokenizer.
/// <para>Every token is a byte slice: ids 0-255 are the raw bytes, and each merge entry appends one
/// token whose bytes are the concatenation of its two parts. Encoding therefore never fails on
/// unknown input — any text maps onto a byte sequence, and the byte sequence maps back exactly.
/// That property matters here because the same tokenizer serves thirteen languages including
/// CJK and Cyrillic, where a word-level vocabulary would need an out-of-vocabulary path.</para>
/// <para>The file format is deliberate: only the merge table and the special-token table are
/// persisted, so the vocabulary is always reconstructable from them and cannot drift out of sync
/// with the merges.</para>
/// </summary>
public sealed class BpeTokenizer
{
    /// <summary>Number of raw-byte tokens that always occupy ids 0..255.</summary>
    public const int BaseTokenCount = 256;

    /// <summary>In-memory file format version written by <see cref="Save"/>.</summary>
    private const int FileFormatVersion = 1;

    /// <summary>Token id to its byte slice. Base tokens come first, merge tokens follow.</summary>
    private readonly List<byte[]> _tokenBytes;

    /// <summary>Composite (left, right) key to merge rank; rank r produces token id 256 + r.</summary>
    private readonly Dictionary<long, int> _mergeRank;

    /// <summary>Special token text to id (language tags, begin/end of sequence).</summary>
    private readonly Dictionary<string, int> _specialIds;

    private BpeTokenizer(List<byte[]> tokenBytes, List<KeyValuePair<long, int>> merges,
        Dictionary<string, int> specialIds)
    {
        _tokenBytes = tokenBytes;
        _specialIds = specialIds;
        _mergeRank = new Dictionary<long, int>(merges.Count);
        foreach (KeyValuePair<long, int> merge in merges)
            _mergeRank[merge.Key] = merge.Value;
    }

    /// <summary>Number of tokens in the vocabulary, special tokens included.</summary>
    public int VocabSize => _tokenBytes.Count;

    /// <summary>Number of merge rules learned on top of the byte layer.</summary>
    public int MergeCount => _mergeRank.Count;

    /// <summary>Special tokens carried by this tokenizer, in id order.</summary>
    public IReadOnlyDictionary<string, int> Specials => _specialIds;

    /// <summary>Resolves a special token name to its id; null when the tokenizer has no such token.</summary>
    public int? SpecialId(string name) => _specialIds.TryGetValue(name, out int id) ? id : null;

    /// <summary>
    /// Builds a tokenizer from a raw merge list, in merge order (merge i produces id 256 + i).
    /// Special tokens are appended after the merge tokens, keeping their relative order.
    /// </summary>
    public static BpeTokenizer FromMerges(IReadOnlyList<(int Left, int Right)> merges,
        IEnumerable<string> specials)
    {
        var tokenBytes = new List<byte[]>(BaseTokenCount + merges.Count + 16);
        for (int i = 0; i < BaseTokenCount; i++)
            tokenBytes.Add([(byte)i]);

        var mergeRanks = new List<KeyValuePair<long, int>>(merges.Count);
        for (int i = 0; i < merges.Count; i++)
        {
            (int left, int right) = merges[i];
            tokenBytes.Add([.. tokenBytes[left], .. tokenBytes[right]]);
            mergeRanks.Add(new KeyValuePair<long, int>(PairKey(left, right), i));
        }

        var specialIds = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string special in specials)
        {
            if (specialIds.ContainsKey(special))
                continue;

            specialIds[special] = tokenBytes.Count;
            tokenBytes.Add(Encoding.UTF8.GetBytes(special));
        }

        return new BpeTokenizer(tokenBytes, mergeRanks, specialIds);
    }

    /// <summary>Loads a tokenizer from its <c>vocab.json</c> file.</summary>
    public static BpeTokenizer Load(string path)
    {
        string json = File.ReadAllText(path, Encoding.UTF8);
        TokenizerFile? file = JsonSerializer.Deserialize<TokenizerFile>(json, JsonOptions);
        if (file == null)
            throw new InvalidDataException($"Tokenizer file is empty or malformed: {path}");

        if (file.Version != FileFormatVersion)
            throw new InvalidDataException(
                $"Tokenizer file version {file.Version} is not supported (expected {FileFormatVersion}): {path}");

        var merges = new List<(int, int)>(file.Merges.Count);
        for (int i = 0; i < file.Merges.Count; i++)
        {
            int[] pair = file.Merges[i];
            if (pair.Length != 2)
                throw new InvalidDataException($"Merge {i} must have exactly two ids: {path}");

            // A merge may only refer to tokens that already exist at that point in the list;
            // anything else means the file was built against a different merge order.
            if (pair[0] < 0 || pair[0] >= BaseTokenCount + i || pair[1] < 0 || pair[1] >= BaseTokenCount + i)
                throw new InvalidDataException($"Merge {i} references a token id that does not exist yet: {path}");

            merges.Add((pair[0], pair[1]));
        }

        return FromMerges(merges, file.Specials);
    }

    /// <summary>Writes the tokenizer to <paramref name="path"/> as <c>vocab.json</c>.</summary>
    public void Save(string path)
    {
        var pairs = new List<int[]>(_mergeRank.Count);
        var ordered = new (int Left, int Right, int Rank)[_mergeRank.Count];
        foreach (KeyValuePair<long, int> merge in _mergeRank)
        {
            int left = (int)(merge.Key >> 32);
            int right = (int)(merge.Key & 0xFFFFFFFF);
            ordered[merge.Value] = (left, right, merge.Value);
        }

        foreach ((int left, int right, int _) in ordered)
            pairs.Add([left, right]);

        var file = new TokenizerFile
        {
            Version = FileFormatVersion,
            Merges = pairs,
            Specials = new List<string>(_specialIds.Keys)
        };

        string json = JsonSerializer.Serialize(file, JsonOptions);
        File.WriteAllText(path, json, new UTF8Encoding(false));
    }

    /// <summary>
    /// Encodes text into token ids. Special token names embedded in the text are preserved as single
    /// ids when they match exactly; everything else goes through the chunker and the merge loop.
    /// </summary>
    public int[] Encode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        var ids = new List<int>(text.Length);
        int position = 0;

        while (position < text.Length)
        {
            string? matchedSpecial = MatchSpecial(text, position);
            if (matchedSpecial != null)
            {
                ids.Add(_specialIds[matchedSpecial]);
                position += matchedSpecial.Length;
                continue;
            }

            string chunk = ReadChunk(text, position);
            foreach (int id in EncodeChunk(Encoding.UTF8.GetBytes(chunk)))
                ids.Add(id);

            position += chunk.Length;
        }

        return ids.ToArray();
    }

    /// <summary>
    /// Decodes token ids back into text by concatenating the byte slices and decoding the whole
    /// sequence as UTF-8 once. Decoding per token would split multi-byte characters that a merge
    /// boundary lands inside.
    /// </summary>
    public string Decode(IEnumerable<int> ids)
    {
        var bytes = new List<byte>();
        foreach (byte[] slice in DecodeBytes(ids))
            bytes.AddRange(slice);

        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    /// <summary>Decodes to raw bytes — used by the trainer, which compares against original bytes.</summary>
    public IEnumerable<byte[]> DecodeBytes(IEnumerable<int> ids)
    {
        foreach (int id in ids)
        {
            if (id >= 0 && id < _tokenBytes.Count)
                yield return _tokenBytes[id];
        }
    }

    /// <summary>Number of ids that round-trip into bytes but do not exist in this vocabulary.</summary>
    public int CountUnknown(IEnumerable<int> ids) =>
        ids.Count(id => id < 0 || id >= _tokenBytes.Count);

    /// <summary>
    /// Byte length of the string a token expands to; used to estimate decode cost without decoding.
    /// </summary>
    public int TokenByteLength(int id) =>
        id >= 0 && id < _tokenBytes.Count ? _tokenBytes[id].Length : 0;

    // ---------- chunking ----------

    /// <summary>
    /// Splits text into training/encoding chunks: ASCII word runs stay together, whitespace runs stay
    /// together, and every other character (CJK, punctuation, symbols) stands alone so merge learning
    /// can operate on it. Concatenating the chunks reproduces the input exactly.
    /// </summary>
    public static IEnumerable<string> SplitChunks(string text)
    {
        int position = 0;
        while (position < text.Length)
        {
            char c = text[position];
            if (char.IsWhiteSpace(c))
            {
                int start = position;
                while (position < text.Length && char.IsWhiteSpace(text[position]))
                    position++;
                yield return text[start..position];
            }
            else if (IsAsciiWordChar(c))
            {
                int start = position;
                while (position < text.Length && IsAsciiWordChar(text[position]))
                    position++;
                yield return text[start..position];
            }
            else
            {
                yield return text.Substring(position, 1);
                position++;
            }
        }
    }

    private static bool IsAsciiWordChar(char c) =>
        (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';

    private static string ReadChunk(string text, int position)
    {
        char c = text[position];
        if (char.IsWhiteSpace(c))
        {
            int start = position;
            while (position < text.Length && char.IsWhiteSpace(text[position]))
                position++;
            return text[start..position];
        }

        if (IsAsciiWordChar(c))
        {
            int start = position;
            while (position < text.Length && IsAsciiWordChar(text[position]))
                position++;
            return text[start..position];
        }

        return text.Substring(position, 1);
    }

    private string? MatchSpecial(string text, int position)
    {
        string? best = null;
        foreach (string special in _specialIds.Keys)
        {
            if (special.Length == 0 || position + special.Length > text.Length)
                continue;

            if (string.CompareOrdinal(text, position, special, 0, special.Length) != 0)
                continue;

            if (best == null || special.Length > best.Length)
                best = special;
        }

        return best;
    }

    // ---------- merge loop ----------

    /// <summary>
    /// Applies merges greedily by rank until no learned pair remains adjacent. Rank order (not
    /// leftmost order) is what keeps this identical to the sequence produced during training.
    /// </summary>
    private List<int> EncodeChunk(byte[] bytes)
    {
        var symbols = new List<int>(bytes.Length);
        foreach (byte b in bytes)
            symbols.Add(b);

        if (_mergeRank.Count == 0)
            return symbols;

        while (symbols.Count > 1)
        {
            int bestRank = int.MaxValue;
            int bestPosition = -1;

            for (int i = 0; i + 1 < symbols.Count; i++)
            {
                int? rank = MergeRank(symbols[i], symbols[i + 1]);
                if (rank != null && rank.Value < bestRank)
                {
                    bestRank = rank.Value;
                    bestPosition = i;
                }
            }

            if (bestPosition < 0)
                break;

            symbols[bestPosition] = BaseTokenCount + bestRank;
            symbols.RemoveAt(bestPosition + 1);
        }

        return symbols;
    }

    /// <summary>Rank of the merge that joins <paramref name="left"/> and <paramref name="right"/>.</summary>
    internal int? MergeRank(int left, int right)
    {
        int rank = _mergeRank.TryGetValue(PairKey(left, right), out int value) ? value : -1;
        return rank < 0 ? null : rank;
    }

    private static long PairKey(int left, int right) => ((long)left << 32) | (uint)right;

    // ---------- file model ----------

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    /// <summary>On-disk <c>vocab.json</c> shape. Kept minimal on purpose: merges plus specials.</summary>
    private sealed class TokenizerFile
    {
        [JsonPropertyName("version")]
        public int Version { get; set; }

        [JsonPropertyName("merges")]
        public List<int[]> Merges { get; set; } = [];

        [JsonPropertyName("specials")]
        public List<string> Specials { get; set; } = [];
    }
}
