using System.Text.RegularExpressions;

namespace CommitAi.Core.Generation;

/// <summary>Strips the decoration models like to add around a commit message.</summary>
public static partial class MessageCleaner
{
    [GeneratedRegex(@"<think>.*?</think>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex ThinkBlock();

    [GeneratedRegex(@"^(?:here(?:'s| is) (?:the |a )?(?:suggested |generated )?commit message|commit message)\s*:\s*", RegexOptions.IgnoreCase)]
    private static partial Regex Label();

    public static string Clean(string raw)
    {
        var text = ThinkBlock().Replace(raw, string.Empty).Replace("\r\n", "\n").Trim();

        // ```text ... ```
        if (text.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewline = text.IndexOf('\n');
            text = firstNewline >= 0 ? text[(firstNewline + 1)..] : string.Empty;
            var closing = text.LastIndexOf("```", StringComparison.Ordinal);
            if (closing >= 0) text = text[..closing];
            text = text.Trim();
        }

        text = Label().Replace(text, string.Empty).Trim();

        if (text.Length >= 2 && text[0] == text[^1] && text[0] is '"' or '\'' or '`')
            text = text[1..^1].Trim();

        var lines = text.Split('\n').Select(l => l.TrimEnd());
        return string.Join('\n', lines).Trim();
    }
}
