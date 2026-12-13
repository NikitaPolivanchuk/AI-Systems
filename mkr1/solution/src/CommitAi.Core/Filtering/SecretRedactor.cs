using System.Text.RegularExpressions;

namespace CommitAi.Core.Filtering;

/// <summary>
/// Masks credentials in the diff before it is sent to a provider. A safety net for well-known formats, not a guarantee.
/// </summary>
public static partial class SecretRedactor
{
    public const string Mask = "[REDACTED]";

    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----.*?(?:-----END [A-Z ]*PRIVATE KEY-----|\z)", RegexOptions.Singleline)]
    private static partial Regex PrivateKey();

    // OpenAI/Anthropic/OpenRouter, Groq, GitHub, Google, AWS, Slack, Hugging Face, JWT.
    [GeneratedRegex(@"\b(?:sk-[A-Za-z0-9_-]{16,}|gsk_[A-Za-z0-9]{16,}|gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|AIza[A-Za-z0-9_-]{30,}|AKIA[A-Z0-9]{16}|xox[abprs]-[A-Za-z0-9-]{10,}|hf_[A-Za-z0-9]{20,}|eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,})")]
    private static partial Regex KnownToken();

    // password = "..." / "apiKey": "..." : only quoted literals, so ordinary code such as token = GetToken() stays readable.
    [GeneratedRegex(@"(?<name>(?:password|passwd|pwd|secret|api[_-]?key|access[_-]?token|auth[_-]?token|client[_-]?secret)[""']?\s*[:=]\s*)(?<q>[""'])(?<value>[^""'\r\n]{6,})\k<q>", RegexOptions.IgnoreCase)]
    private static partial Regex Assignment();

    public static (string Text, int Count) Redact(string text)
    {
        var count = 0;
        string Hit(string replacement) { count++; return replacement; }

        text = PrivateKey().Replace(text, _ => Hit(Mask));
        text = KnownToken().Replace(text, _ => Hit(Mask));
        text = Assignment().Replace(text, m => m.Groups["value"].Value == Mask
            ? m.Value
            : Hit($"{m.Groups["name"].Value}{m.Groups["q"].Value}{Mask}{m.Groups["q"].Value}"));
        return (text, count);
    }
}
