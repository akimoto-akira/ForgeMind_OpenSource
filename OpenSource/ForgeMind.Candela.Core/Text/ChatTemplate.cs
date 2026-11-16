// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text;

namespace ForgeMind.Candela.Text;

/// <summary>One turn of a request context. Roles are the standard three; nothing else is accepted.</summary>
public sealed record ChatMessage(string Role, string Content);

/// <summary>
/// The single definition of how a request context is rendered into training text and into model
/// input. Trainer and runtime both call this: if the two rendered even one byte differently, the
/// model would be trained on one template and served another, which shows up only as bad output.
/// </summary>
public static class ChatTemplate
{
    public const string StartMarker = "<|im_start|>";
    public const string EndMarker = "<|im_end|>";
    public const string RoleSystem = "system";
    public const string RoleUser = "user";
    public const string RoleAssistant = "assistant";

    /// <summary>Markers that must exist as single tokens in the vocabulary.</summary>
    public static readonly IReadOnlyList<string> Markers = [StartMarker, EndMarker];

    public static bool IsKnownRole(string role) =>
        role is RoleSystem or RoleUser or RoleAssistant;

    /// <summary>
    /// Renders the turns that lead up to an answer and stops at the assistant opener. This is what
    /// the model sees before it generates: the prompt carries no trailing content of its own.
    /// </summary>
    public static string RenderPrompt(IReadOnlyList<ChatMessage> messages)
    {
        var text = new StringBuilder();
        foreach (ChatMessage message in messages)
        {
            if (!IsKnownRole(message.Role))
                throw new ArgumentException($"unknown role '{message.Role}'", nameof(messages));

            text.Append(StartMarker).Append(message.Role).Append('\n')
                .Append(message.Content).Append(EndMarker);
        }

        text.Append(StartMarker).Append(RoleAssistant).Append('\n');
        return text.ToString();
    }

    /// <summary>
    /// Renders a supervised training text: the prompt, the answer, and the closing marker. The
    /// answer is stored exactly as the model must reproduce it, with no wrapper of any kind.
    /// </summary>
    public static string RenderSample(IReadOnlyList<ChatMessage> messages, string answer) =>
        RenderPrompt(messages) + answer + EndMarker;

    /// <summary>
    /// Parses the opening of a context for logging; returns null when the text is not a rendered
    /// prompt. Used by the trainer to report what it actually built.
    /// </summary>
    public static string? ReadRole(string text, int position)
    {
        if (position < 0 || position + StartMarker.Length >= text.Length)
            return null;
        if (!text.AsSpan(position).StartsWith(StartMarker, StringComparison.Ordinal))
            return null;

        int start = position + StartMarker.Length;
        int newline = text.IndexOf('\n', start);
        if (newline < 0)
            return null;

        string role = text[start..newline].Trim();
        return IsKnownRole(role) ? role : null;
    }
}
