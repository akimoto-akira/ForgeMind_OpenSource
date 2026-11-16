// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text;

namespace ForgeMind.Candela.Text;

/// <summary>
/// Character-level conversation rendering for the deterministic model.
/// <para>The model consumes exactly one character per layer, so every structural marker is a single
/// UTF-16 code unit instead of a string like <c>&lt;|im_end|&gt;</c>. Two reasons, both measured:</para>
/// <para>1. Cost — the string markers spend eleven layers each. A single turn carries four of them,
/// which is forty-four layers of a context that is only a thousand long.</para>
/// <para>2. Correctness — a string marker can be forged by text that happens to contain it. Content
/// that mentions <c>&lt;|im_end|&gt;</c> would be indistinguishable from a real turn boundary, and in a
/// lookup model that is not a wrong prediction to be corrected later, it is a wrong answer, delivered
/// confidently and forever.</para>
/// <para>These code units are therefore reserved: content must not contain them
/// (<see cref="HasMarker"/>), and rendering refuses such content instead of writing an ambiguous
/// stream.</para>
/// </summary>
public static class CharChat
{
    /// <summary>Start of a system message (U+0001).</summary>
    public const char StartOfSystem = '\u0001';

    /// <summary>Start of a user message (U+0002).</summary>
    public const char StartOfUser = '\u0002';

    /// <summary>Start of an assistant message (U+0003). Also the marker a prompt ends with.</summary>
    public const char StartOfAssistant = '\u0003';

    /// <summary>End of any message (U+0004).</summary>
    public const char EndOfMessage = '\u0004';

    /// <summary>True when the character is one of the reserved structural markers.</summary>
    public static bool IsMarker(char c) => c is >= StartOfSystem and <= EndOfMessage;

    /// <summary>True when the text contains a reserved marker, which content is not allowed to hold.</summary>
    public static bool HasMarker(string text)
    {
        foreach (char c in text)
        {
            if (IsMarker(c))
                return true;
        }

        return false;
    }

    /// <summary>Marker that opens a message of the given role.</summary>
    public static char StartOf(string role) => role switch
    {
        ChatTemplate.RoleSystem => StartOfSystem,
        ChatTemplate.RoleUser => StartOfUser,
        ChatTemplate.RoleAssistant => StartOfAssistant,
        _ => throw new ArgumentException($"unknown role '{role}'", nameof(role))
    };

    /// <summary>
    /// Renders every message as <c>marker + content + end</c>. This is the whole vocabulary the tree
    /// learns: no JSON syntax, no role words, no escaped text — only the conversation itself.
    /// </summary>
    public static string RenderBody(IEnumerable<ChatMessage> messages)
    {
        var text = new StringBuilder();

        foreach (ChatMessage message in messages)
            AppendMessage(text, message.Role, message.Content);

        return text.ToString();
    }

    /// <summary>
    /// The request side of a record: every message, then the assistant marker that opens the answer.
    /// A prompt always ends here, which is the shape the runtime feeds and the only input the tree
    /// accepts.
    /// </summary>
    public static string RenderPrompt(IEnumerable<ChatMessage> messages) =>
        RenderBody(messages) + StartOfAssistant;

    /// <summary>
    /// The complete record: the turns that lead up to the answer, then the answer as the assistant's
    /// own message. Records and prompts are rendered by the same code so a walk down the tree lands
    /// where the builder left the answer.
    /// </summary>
    public static string RenderSample(IEnumerable<ChatMessage> messages) => RenderBody(messages);

    /// <summary>The complete record when the answer is carried separately from the turns.</summary>
    public static string RenderSample(IEnumerable<ChatMessage> prompt, string answer)
    {
        var text = new StringBuilder(RenderBody(prompt));
        AppendMessage(text, ChatTemplate.RoleAssistant, answer);
        return text.ToString();
    }

    private static void AppendMessage(StringBuilder text, string role, string content)
    {
        if (!ChatTemplate.IsKnownRole(role))
            throw new InvalidDataException($"unsupported role '{role}'");
        if (HasMarker(content))
            throw new InvalidDataException(
                $"content of role '{role}' contains a reserved control character");

        text.Append(StartOf(role)).Append(content).Append(EndOfMessage);
    }
}
