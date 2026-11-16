// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

namespace ForgeMind.Candela.Text;

/// <summary>
/// Learns a byte-level BPE merge table from a text corpus.
/// <para>The merge loop keeps a global pair count and updates it incrementally as merges are applied,
/// instead of recounting the whole corpus per merge; that is what makes a few thousand documents
/// with an eight-thousand-merge vocabulary finish in one pass.</para>
/// <para>Merges are inserted into <see cref="BpeTokenizer"/> in rank order, so encoding reproduces
/// exactly the segmentation the learner saw. The two sides must not be given separate merge orders —
/// that would silently change what the model was trained on.</para>
/// </summary>
public static class BpeTrainer
{
    /// <summary>Result of one training run: the tokenizer plus what the learner actually consumed.</summary>
    public sealed class Result
    {
        /// <summary>The learned tokenizer.</summary>
        public required BpeTokenizer Tokenizer { get; init; }

        /// <summary>Characters read from the corpus (bounded by <c>maxChars</c>).</summary>
        public required long CharactersRead { get; init; }

        /// <summary>Symbols after the initial byte expansion.</summary>
        public required long InitialSymbols { get; init; }

        /// <summary>Symbols after all merges were applied.</summary>
        public required long FinalSymbols { get; init; }

        /// <summary>Merge rules actually appended (fewer than requested when no pair repeats).</summary>
        public required int MergeCount { get; init; }
    }

    /// <summary>
    /// Trains a tokenizer to approximately <paramref name="targetVocabSize"/> tokens (base bytes plus
    /// merges plus specials). Learning stops early when no adjacent pair repeats twice, which is the
    /// normal outcome on a small corpus.
    /// </summary>
    public static Result Train(IEnumerable<string> texts, int targetVocabSize,
        IReadOnlyList<string>? specials = null, long maxChars = 20_000_000)
    {
        IReadOnlyList<string> specialList = specials ?? [];
        int mergeTarget = Math.Max(0, targetVocabSize - BpeTokenizer.BaseTokenCount - specialList.Count);

        // Each chunk becomes one symbol sequence; the chunker guarantees the corpus is reproduced by
        // concatenating all sequences, so nothing is silently dropped.
        List<List<int>> sequences = [];
        var counts = new Dictionary<long, int>(1 << 16);
        long characters = 0;
        long initialSymbols = 0;

        foreach (string text in texts)
        {
            if (characters >= maxChars)
                break;

            foreach (string chunk in BpeTokenizer.SplitChunks(text))
            {
                if (characters >= maxChars)
                    break;

                characters += chunk.Length;

                byte[] bytes = System.Text.Encoding.UTF8.GetBytes(chunk);
                var symbols = new List<int>(bytes.Length);
                foreach (byte b in bytes)
                    symbols.Add(b);

                initialSymbols += symbols.Count;
                sequences.Add(symbols);

                for (int i = 0; i + 1 < symbols.Count; i++)
                    Increment(counts, PairKey(symbols[i], symbols[i + 1]));
            }
        }

        var merges = new List<(int, int)>(mergeTarget);
        long currentSymbols = initialSymbols;

        while (merges.Count < mergeTarget)
        {
            (long bestKey, int bestCount) = FindBestPair(counts);
            if (bestCount < 2)
                break;

            int left = (int)(bestKey >> 32);
            int right = (int)(bestKey & 0xFFFFFFFF);
            int newId = BpeTokenizer.BaseTokenCount + merges.Count;
            merges.Add((left, right));

            currentSymbols -= bestCount;
            ApplyMerge(sequences, counts, left, right, newId);
        }

        var tokenizer = BpeTokenizer.FromMerges(merges, specialList);

        return new Result
        {
            Tokenizer = tokenizer,
            CharactersRead = characters,
            InitialSymbols = initialSymbols,
            FinalSymbols = currentSymbols,
            MergeCount = merges.Count
        };
    }

    /// <summary>
    /// Rewrites every occurrence of (left, right) into <paramref name="newId"/>, adjusting the pair
    /// counts for the neighbours that disappear and appear. Overlapping chains (the "aaa" case) must
    /// not advance the cursor, otherwise the second occurrence is missed.
    /// </summary>
    private static void ApplyMerge(List<List<int>> sequences, Dictionary<long, int> counts,
        int left, int right, int newId)
    {
        foreach (List<int> symbols in sequences)
        {
            int i = 0;
            while (i + 1 < symbols.Count)
            {
                if (symbols[i] != left || symbols[i + 1] != right)
                {
                    i++;
                    continue;
                }

                if (i > 0)
                {
                    Decrement(counts, PairKey(symbols[i - 1], left));
                    Increment(counts, PairKey(symbols[i - 1], newId));
                }

                if (i + 2 < symbols.Count)
                {
                    Decrement(counts, PairKey(right, symbols[i + 2]));
                    Increment(counts, PairKey(newId, symbols[i + 2]));
                }

                symbols[i] = newId;
                symbols.RemoveAt(i + 1);
            }
        }

        counts.Remove(PairKey(left, right));
    }

    private static (long Key, int Count) FindBestPair(Dictionary<long, int> counts)
    {
        long bestKey = -1;
        int bestCount = 0;

        foreach (KeyValuePair<long, int> entry in counts)
        {
            if (entry.Value > bestCount)
            {
                bestCount = entry.Value;
                bestKey = entry.Key;
            }
        }

        return (bestKey, bestCount);
    }

    private static long PairKey(int left, int right) => ((long)left << 32) | (uint)right;

    private static void Increment(Dictionary<long, int> counts, long key) =>
        counts[key] = counts.TryGetValue(key, out int value) ? value + 1 : 1;

    private static void Decrement(Dictionary<long, int> counts, long key)
    {
        if (!counts.TryGetValue(key, out int value))
            return;

        if (value <= 1)
            counts.Remove(key);
        else
            counts[key] = value - 1;
    }
}
