using Microsoft.Extensions.FileSystemGlobbing;
using System.Text.RegularExpressions;

namespace AiCommit;

public static partial class ChangeClassifier
{
    [GeneratedRegex(@"(^|/)(tests?|__tests__|spec)/|(Tests?|Spec)\.\w+$|(^|/)test_[^/]*\.py$|\.(test|spec)\.[jt]sx?$",
        RegexOptions.IgnoreCase)]
    private static partial Regex TestPath();

    [GeneratedRegex(@"\.(md|rst|txt)$|(^|/)docs?/", RegexOptions.IgnoreCase)]
    private static partial Regex DocPath();
    
    public static string? SuggestType(IEnumerable<FileChange> files)
    {
        var paths = files.Select(f => f.Path.Replace('\\', '/')).ToList();
        if (paths.Count == 0) return null;
        if (paths.All(p => TestPath().IsMatch(p))) return "test";
        if (paths.All(p => DocPath().IsMatch(p))) return "docs";
        return null;
    }
}

public static class TokenEstimator
{
    public static int Estimate(string text) => (text.Length + 2) / 3;

    public static string Truncate(string text, int maxTokens)
    {
        var maxChars = maxTokens * 3;
        return text.Length <= maxChars ? text : text[..maxChars] + "\n[... truncated ...]";
    }
}

public sealed class DiffProcessor
{
    private static readonly string[] NoiseGlobs =
    [
        "**/package-lock.json", "**/yarn.lock", "**/pnpm-lock.yaml", "**/poetry.lock",
        "**/uv.lock", "**/Cargo.lock", "**/composer.lock", "**/packages.lock.json",
        "**/*.min.js", "**/*.min.css", "**/*.map", "**/*.snap",
        "**/bin/**", "**/obj/**", "**/dist/**", "**/node_modules/**", "**/vendor/**",
    ];

    private readonly Matcher _noise = CreateMatcher();

    private static Matcher CreateMatcher()
    {
        var m = new Matcher(StringComparison.OrdinalIgnoreCase);
        m.AddIncludePatterns(NoiseGlobs);
        return m;
    }

    public IReadOnlyList<FileChange> Prepare(IEnumerable<FileChange> changes) =>
        changes.Select(c =>
            c.IsBinary ? Omit(c, "binary file") :
            _noise.Match(c.Path.Replace('\\', '/')).HasMatches ? Omit(c, "lock or generated file") :
            c).ToList();

    private static FileChange Omit(FileChange c, string reason) => c with
    {
        Omitted = true,
        Patch = $"{c.Path}: {c.Status.ToLowerInvariant()}, +{c.Added}/-{c.Deleted} lines ({reason}, content omitted)",
    };
}