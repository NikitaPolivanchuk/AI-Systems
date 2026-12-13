using System.Text.RegularExpressions;
using CommitAi.Core.Config;

namespace CommitAi.Core.Notations;

/// <summary>A commit message convention: what the model is told and what the validator enforces.</summary>
public sealed record Notation(
    string Style,
    string Description,
    IReadOnlyList<string> Rules,
    IReadOnlyList<string> Examples,
    Regex? SubjectPattern,
    int MaxSubjectLength,
    bool AllowBody)
{
    public static readonly IReadOnlyList<string> BuiltInStyles = ["conventional", "gitmoji", "simple", "custom"];

    /// <summary>Starts from the built-in style, then applies the project's overrides and additions.</summary>
    public static Notation FromConfig(NotationConfig cfg)
    {
        var style = (cfg.Style ?? "conventional").Trim().ToLowerInvariant();
        var baseNotation = style switch
        {
            "conventional" => Conventional,
            "gitmoji" => Gitmoji,
            "simple" => Simple,
            "custom" => Custom,
            _ => throw new ConfigException(
                $"Unknown notation style '{cfg.Style}'. Use one of: {string.Join(", ", BuiltInStyles)}."),
        };

        Regex? pattern = baseNotation.SubjectPattern;
        if (!string.IsNullOrWhiteSpace(cfg.Pattern))
        {
            try { pattern = new Regex(cfg.Pattern, RegexOptions.CultureInvariant); }
            catch (ArgumentException ex) { throw new ConfigException($"Invalid notation.pattern regex: {ex.Message}", ex); }
        }

        return baseNotation with
        {
            Description = string.IsNullOrWhiteSpace(cfg.Description) ? baseNotation.Description : cfg.Description!,
            Rules = [.. baseNotation.Rules, .. cfg.Rules ?? []],
            Examples = [.. baseNotation.Examples, .. cfg.Examples ?? []],
            SubjectPattern = pattern,
            MaxSubjectLength = cfg.MaxSubjectLength is > 0 ? cfg.MaxSubjectLength.Value : baseNotation.MaxSubjectLength,
            AllowBody = cfg.AllowBody ?? baseNotation.AllowBody,
        };
    }

    private static readonly Notation Conventional = new(
        "conventional",
        "Conventional Commits 1.0: <type>(<optional scope>): <description>",
        [
            "Allowed types: feat, fix, docs, style, refactor, perf, test, build, ci, chore, revert.",
            "Use feat for new functionality and fix for bug fixes; use refactor when behaviour does not change.",
            "The scope is optional: a short noun for the affected area, such as a module or folder name.",
            "Mark a breaking change with '!' after the type or scope and add a 'BREAKING CHANGE:' footer.",
        ],
        [
            "feat(auth): add refresh token rotation",
            "fix: prevent crash when the save file is empty",
            "refactor(inventory): split item stacking into its own service",
        ],
        new Regex(@"^(feat|fix|docs|style|refactor|perf|test|build|ci|chore|revert)(\([^()\s][^()]*\))?!?: \S.*$", RegexOptions.CultureInvariant),
        72,
        true);

    private static readonly Notation Gitmoji = new(
        "gitmoji",
        "Gitmoji: start the subject with one emoji that matches the kind of change, then a space and a description.",
        [
            "Use a single emoji (the character itself or its :code:) as the first token of the subject.",
            "Typical choices: ✨ new feature, 🐛 bug fix, ♻️ refactor, 📝 documentation, ✅ tests, ⚡️ performance, 🔧 configuration, 🔥 remove code.",
        ],
        [
            "✨ Add refresh token rotation",
            "🐛 Fix crash when the save file is empty",
            "♻️ Split item stacking into its own service",
        ],
        new Regex(@"^(:[a-z0-9_+-]+:|\p{So}️?|[\uD800-\uDBFF][\uDC00-\uDFFF]️?)\s+\S.*$", RegexOptions.CultureInvariant),
        72,
        true);

    private static readonly Notation Simple = new(
        "simple",
        "Plain English: one short imperative sentence.",
        [
            "Start with a capital letter and an imperative verb such as Add, Fix, Remove, Update, Rename.",
            "Do not use type prefixes, emoji or brackets.",
        ],
        [
            "Add refresh token rotation",
            "Fix crash when the save file is empty",
        ],
        new Regex(@"^\S.*$", RegexOptions.CultureInvariant),
        72,
        true);

    private static readonly Notation Custom = new(
        "custom",
        "Follow the project's own rules listed below.",
        [],
        [],
        null,
        72,
        true);
}
