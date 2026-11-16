// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text;
using ForgeMind.Candela.Text;

namespace ForgeMind.Candela.Data;

/// <summary>Why a lookup ended the way it did. Every value is a decision, never a guess.</summary>
public enum ContextMatch
{
    /// <summary>The record was found and its answer was reproduced.</summary>
    Matched,

    /// <summary>The input was a complete record: nothing was left to answer.</summary>
    Complete,

    /// <summary>The input is longer than the configured context, so it cannot be represented at all.</summary>
    TooLong,

    /// <summary>The input is not a request shape (empty, or not ending at an assistant marker).</summary>
    Malformed,

    /// <summary>No record in the training set continues with that character.</summary>
    Missing,

    /// <summary>The input ends where more than one record continues differently.</summary>
    Ambiguous
}

/// <summary>Outcome of one lookup: the verdict and, when it matched, the reproduced answer.</summary>
public readonly record struct ContextAnswer(ContextMatch Kind, string Tail)
{
    /// <summary>True when an answer was reproduced.</summary>
    public bool IsReproduced => Kind == ContextMatch.Matched;
}

/// <summary>
/// The deterministic model: a prefix tree over the rendered training records, addressed one character
/// per layer.
/// <para>Layer p holds nodes whose outgoing edges are keyed by the character at position p of a
/// record; walking an edge moves to a node in layer p+1. A node that ends a record is terminal, so a
/// walk that consumes the whole input and then has exactly one continuation all the way to a terminal
/// ends at the answer that record holds.</para>
/// <para>There are no weights and no arithmetic: the same input reaches the same node and therefore
/// the same answer, bit for bit, forever.</para>
/// <para>Chains with a single continuation collapse into one labelled edge (path compression), because
/// natural text diverges within the first characters and then runs unique for hundreds. Without that
/// compression the node count is corpus length times context length — at a thousand layers that is
/// nine hundred million nodes for a nine hundred thousand character corpus. With it, nodes are the
/// branch points only and the rest lives in edge labels.</para>
/// </summary>
public sealed class ContextTree
{
    private const uint Magic = 0x43545231; // "CTR1"
    private const int FileVersion = 1;

    private sealed class Node
    {
        public bool Terminal;
        public readonly Dictionary<char, Edge> Children = new();
    }

    private sealed class Edge
    {
        public string Label;
        public Node Target;

        public Edge(string label, Node target)
        {
            Label = label;
            Target = target;
        }
    }

    private Node _root = new();

    /// <summary>Longest input this tree can represent, in characters (= layers).</summary>
    public int ContextLength { get; private set; }

    /// <summary>Records inserted into the tree.</summary>
    public int RecordCount { get; private set; }

    /// <summary>Records skipped because they are longer than <see cref="ContextLength"/>.</summary>
    public int SkippedCount { get; private set; }

    /// <summary>Branch nodes plus terminal nodes remaining after compression.</summary>
    public int NodeCount { get; private set; }

    /// <summary>Compressed edges.</summary>
    public int EdgeCount { get; private set; }

    /// <summary>Characters stored inside edge labels — the tree's real payload.</summary>
    public long StoredCharacters { get; private set; }

    /// <summary>Deepest record, in characters from the root.</summary>
    public int MaxDepth { get; private set; }

    /// <summary>Records longer than the context are skipped, not truncated: a truncated record would
    /// claim a prefix that no answer belongs to. The count is reported so the loss is visible.</summary>
    public static ContextTree Build(IEnumerable<string> records, int contextLength)
    {
        if (contextLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(contextLength), contextLength, "context length must be positive");

        var tree = new ContextTree { ContextLength = contextLength };

        foreach (string record in records)
        {
            if (record.Length > contextLength)
            {
                tree.SkippedCount++;
                continue;
            }

            if (record.Length == 0)
            {
                tree.SkippedCount++;
                continue;
            }

            tree.Insert(record);
            tree.RecordCount++;
            if (record.Length > tree.MaxDepth)
                tree.MaxDepth = record.Length;
        }

        Compress(tree._root);
        tree.Measure();
        return tree;
    }

    private void Insert(string text)
    {
        Node node = _root;

        foreach (char c in text)
        {
            if (!node.Children.TryGetValue(c, out Edge? edge))
            {
                var target = new Node();
                edge = new Edge(c.ToString(), target);
                node.Children[c] = edge;
            }

            node = edge.Target;
        }

        node.Terminal = true;
    }

    /// <summary>
    /// Folds every node that neither ends a record nor branches into its parent's edge. This is the
    /// rule "a single continuation is the rest of the content": storage-wise it turns a thousand
    /// layered single nodes into one label, and lookup-wise it means the answer can be appended in one
    /// step instead of a thousand switches.
    /// </summary>
    private static void Compress(Node node)
    {
        foreach (Edge edge in node.Children.Values)
        {
            Node target = edge.Target;

            while (!target.Terminal && target.Children.Count == 1)
            {
                Edge only = target.Children.Values.First();
                edge.Label += only.Label;
                target = only.Target;
            }

            edge.Target = target;
        }

        foreach (Edge edge in node.Children.Values)
            Compress(edge.Target);
    }

    private void Measure()
    {
        NodeCount = 0;
        EdgeCount = 0;
        StoredCharacters = 0;

        var stack = new Stack<Node>();
        stack.Push(_root);

        while (stack.Count > 0)
        {
            Node node = stack.Pop();
            NodeCount++;

            foreach (Edge edge in node.Children.Values)
            {
                EdgeCount++;
                StoredCharacters += edge.Label.Length;
                stack.Push(edge.Target);
            }
        }
    }

    /// <summary>
    /// Answers a request. The input must be a request shape — non-empty, no longer than the context,
    /// ending at an assistant marker — and the remainder must be unique all the way to the end of a
    /// record. Anything less is refused: a partially determined answer is not an answer.
    /// </summary>
    public ContextAnswer Query(string input)
    {
        if (input.Length == 0 || input[^1] != CharChat.StartOfAssistant)
            return new ContextAnswer(ContextMatch.Malformed, "");

        if (input.Length > ContextLength)
            return new ContextAnswer(ContextMatch.TooLong, "");

        Node node = _root;
        int i = 0;

        while (i < input.Length)
        {
            if (!node.Children.TryGetValue(input[i], out Edge? edge))
                return new ContextAnswer(ContextMatch.Missing, "");

            int inLabel = 0;
            while (inLabel < edge.Label.Length && i < input.Length)
            {
                if (edge.Label[inLabel] != input[i])
                    return new ContextAnswer(ContextMatch.Missing, "");

                inLabel++;
                i++;
            }

            if (i == input.Length)
            {
                // The input ran out inside this edge: the rest of the label is already determined, and
                // so is everything below it as long as nothing branches.
                var tail = new StringBuilder();
                tail.Append(edge.Label, inLabel, edge.Label.Length - inLabel);

                Node cursor = edge.Target;

                while (true)
                {
                    if (cursor.Terminal)
                    {
                        // A record ends here, but if longer records also pass through, the remainder is
                        // not unique and there is nothing honest to answer.
                        if (cursor.Children.Count > 0)
                            return new ContextAnswer(ContextMatch.Ambiguous, "");

                        break;
                    }

                    if (cursor.Children.Count != 1)
                        return new ContextAnswer(ContextMatch.Ambiguous, "");

                    Edge only = cursor.Children.Values.First();
                    tail.Append(only.Label);
                    cursor = only.Target;
                }

                return Finish(tail.ToString());
            }

            node = edge.Target;
        }

        return new ContextAnswer(ContextMatch.Missing, "");
    }

    /// <summary>
    /// The remainder of a record must be exactly one answer: a message end, with no further marker
    /// inside. Anything else means the input stopped before the final turn and the "answer" would
    /// contain the rest of the conversation.
    /// </summary>
    private static ContextAnswer Finish(string tail)
    {
        if (tail.Length == 0)
            return new ContextAnswer(ContextMatch.Complete, "");

        if (tail[^1] != CharChat.EndOfMessage)
            return new ContextAnswer(ContextMatch.Malformed, "");

        string answer = tail[..^1];

        if (CharChat.HasMarker(answer))
            return new ContextAnswer(ContextMatch.Malformed, "");

        return answer.Length == 0
            ? new ContextAnswer(ContextMatch.Complete, "")
            : new ContextAnswer(ContextMatch.Matched, answer);
    }

    // ---------- persistence ----------

    /// <summary>
    /// Writes the tree as it stands. Labels are written as explicit UTF-16 code units rather than
    /// UTF-8 text: a lone surrogate survives a code-unit copy and does not survive a UTF-8 round
    /// trip, and the tree must reproduce whatever the corpus contained, character for character.
    /// </summary>
    public void Save(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (directory is not null)
            Directory.CreateDirectory(directory);

        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var writer = new BinaryWriter(stream, Encoding.UTF8);

        writer.Write(Magic);
        writer.Write(FileVersion);
        writer.Write(ContextLength);
        writer.Write(RecordCount);
        writer.Write(SkippedCount);
        writer.Write(MaxDepth);
        WriteNode(writer, _root);
    }

    private static void WriteNode(BinaryWriter writer, Node node)
    {
        writer.Write(node.Terminal);
        writer.Write(node.Children.Count);

        foreach (Edge edge in node.Children.Values)
        {
            writer.Write(edge.Label.Length);
            foreach (char c in edge.Label)
                writer.Write((ushort)c);

            WriteNode(writer, edge.Target);
        }
    }

    /// <summary>Reads back what <see cref="Save"/> wrote.</summary>
    public static ContextTree Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"context tree not found at the configured path: {path}", path);

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read);
        using var reader = new BinaryReader(stream, Encoding.UTF8);

        if (reader.ReadUInt32() != Magic)
            throw new InvalidDataException($"{path}: not a context tree file");

        int version = reader.ReadInt32();
        if (version != FileVersion)
            throw new InvalidDataException($"{path}: unsupported tree version {version}");

        var tree = new ContextTree
        {
            ContextLength = reader.ReadInt32(),
            RecordCount = reader.ReadInt32(),
            SkippedCount = reader.ReadInt32(),
            MaxDepth = reader.ReadInt32()
        };

        tree._root = ReadNode(reader);
        tree.Measure();
        return tree;
    }

    private static Node ReadNode(BinaryReader reader)
    {
        var node = new Node { Terminal = reader.ReadBoolean() };
        int childCount = reader.ReadInt32();

        for (int i = 0; i < childCount; i++)
        {
            int labelLength = reader.ReadInt32();
            var label = new StringBuilder(labelLength);
            for (int c = 0; c < labelLength; c++)
                label.Append((char)reader.ReadUInt16());

            var edge = new Edge(label.ToString(), ReadNode(reader));
            node.Children[edge.Label[0]] = edge;
        }

        return node;
    }
}
