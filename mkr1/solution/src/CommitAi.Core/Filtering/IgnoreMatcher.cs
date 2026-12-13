using CommitAi.Core.Config;

namespace CommitAi.Core.Filtering;

/// <summary>Decides which changed files the model never sees. Patterns use .gitignore syntax.</summary>
public sealed class IgnoreMatcher
{
    /// <summary>Secrets and noisy generated files that should never be sent to a model.</summary>
    public static readonly IReadOnlyList<string> DefaultPatterns =
    [
        ".env", ".env.*", "*.pem", "*.pfx", "*.p12", "*.key", "id_rsa", "id_ed25519",
        "package-lock.json", "yarn.lock", "pnpm-lock.yaml", "*.min.js", "*.min.css",
    ];

    private readonly Ignore.Ignore _rules = new();

    public IgnoreMatcher(IEnumerable<string> patterns) => _rules.Add(patterns);

    public static IgnoreMatcher Create(CommitAiConfig config, string repoRoot)
    {
        var patterns = new List<string>();
        if (config.UseDefaultIgnores) patterns.AddRange(DefaultPatterns);
        patterns.AddRange(config.Ignore);

        var file = Path.Combine(repoRoot, ConfigLoader.IgnoreFileName);
        if (File.Exists(file)) patterns.AddRange(File.ReadAllLines(file));

        return new IgnoreMatcher(patterns);
    }

    /// <param name="path">Repo-relative path with '/' separators, as git prints it.</param>
    public bool IsIgnored(string path) => _rules.IsIgnored(path);
}
