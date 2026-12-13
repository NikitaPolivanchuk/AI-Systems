using CommitAi.Core.Config;
using CommitAi.Core.Filtering;
using CommitAi.Core.Generation;

namespace CommitAi.Core.Git;

/// <summary>Everything the model gets to see about the change.</summary>
public sealed record DiffSnapshot(
    int TotalFiles,
    IReadOnlyList<ChangedFile> Files,
    IReadOnlyList<string> IgnoredPaths,
    string? Branch,
    IReadOnlyList<string> RecentSubjects,
    int RedactedSecrets = 0)
{
    public bool IsEmpty => TotalFiles == 0;
    public bool AllIgnored => TotalFiles > 0 && Files.Count == 0;
    public int DiffChars => Files.Sum(f => f.Diff?.Length ?? 0);
    /// <summary>True when at least one text file was cut short or left out of the diff to fit the size limits.</summary>
    public bool Truncated => Files.Any(f => f.DiffTruncated || (!f.IsBinary && f.Status != 'D' && f.Diff is null));
}

public sealed class DiffCollector(GitService git, IgnoreMatcher matcher, CommitAiConfig config)
{
    private const int MinUsefulChars = 200;
    /// <summary>"### path" header and truncation marker around each diff.</summary>
    private const int FileOverhead = 40;

    public async Task<DiffSnapshot> CollectAsync(DiffSource source, CancellationToken ct = default)
    {
        var changed = await git.GetChangedFilesAsync(source, ct);
        var ignored = changed.Where(f => matcher.IsIgnored(f.Path)).Select(f => f.Path).ToList();
        var files = changed.Where(f => !matcher.IsIgnored(f.Path)).ToList();

        // For historical commits the current branch and log say nothing about the state back then.
        var isStaged = source == DiffSource.Staged;
        var branch = isStaged ? await git.GetBranchAsync(ct) : null;
        var recent = isStaged ? await git.GetRecentSubjectsAsync(config.RecentCommitsForStyle, ct) : [];

        // Small changes first: they give the broadest coverage for a fixed character budget.
        // Deleted and binary files are only listed, their content says nothing useful.
        var order = Enumerable.Range(0, files.Count)
            .Where(i => !files[i].IsBinary && files[i].Status != 'D')
            .OrderBy(i => (files[i].Added ?? 0) + (files[i].Deleted ?? 0))
            .ToList();

        // The budget covers the file list too, not only the diffs.
        var remaining = config.Limits.MaxTotalChars - PromptBuilder.DescribeFiles(files).Length;
        var redacted = 0;
        foreach (var i in order)
        {
            if (remaining < MinUsefulChars) break;
            var diff = await ReadDiffAsync(source, files[i].Path, ct);
            if (config.RedactSecrets) // before truncation, so a cut cannot hide half of a secret
            {
                (diff, var count) = SecretRedactor.Redact(diff);
                redacted += count;
            }
            var (text, truncated) = TruncateAtLine(diff, Math.Min(config.Limits.MaxCharsPerFile, remaining));
            remaining -= text.Length + files[i].Path.Length + FileOverhead;
            files[i] = files[i] with { Diff = text, DiffTruncated = truncated };
        }

        return new DiffSnapshot(changed.Count, files, ignored, branch, recent, redacted);
    }

    private async Task<string> ReadDiffAsync(DiffSource source, string path, CancellationToken ct)
    {
        var context = config.Limits.ContextLines;
        if (NotebookText.IsNotebook(path))
        {
            var before = await git.GetFileContentAsync(source.OldRevision, path, ct);
            var after = await git.GetFileContentAsync(source.NewRevision, path, ct);
            var oldText = before is null ? string.Empty : NotebookText.Extract(before);
            var newText = after is null ? null : NotebookText.Extract(after);
            if (oldText is not null && newText is not null)
            {
                var diff = await git.DiffTextsAsync(oldText, newText, context, ct);
                return diff.Length > 0 ? diff : "(only cell outputs or metadata changed)";
            }
        }
        return await git.GetFileDiffAsync(source, path, context, ct);
    }

    internal static (string Text, bool Truncated) TruncateAtLine(string text, int max)
    {
        if (text.Length <= max) return (text, false);
        var cut = text.LastIndexOf('\n', max - 1);
        return (text[..(cut > 0 ? cut : max)], true);
    }
}
