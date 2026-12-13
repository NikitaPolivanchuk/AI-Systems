using System.ComponentModel;
using System.Text;
using System.Text.Json;
using CommitAi.Core.Generation;
using CommitAi.Core.Git;
using CommitAi.Core.Llm;
using CommitAi.Core.Logging;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CommitAi.Cli.Commands;

/// <summary>
/// Runs the same pipeline over commits that already exist. Gives a repeatable evaluation on real diffs
/// without touching the repository; results are kept apart from the usage log.
/// </summary>
internal sealed class ReplayCommand : AsyncCommand<ReplayCommand.Settings>
{
    public sealed class Settings : MessageSettings
    {
        [CommandOption("-k|--last <N>")]
        [Description("How many of the latest non-merge commits to take.")]
        [DefaultValue(10)]
        public int Last { get; init; }

        [CommandOption("-o|--out <DIR>")]
        [Description("Folder for replay.jsonl and replay.md.")]
        [DefaultValue("commitai-replay")]
        public string Out { get; init; } = "commitai-replay";

        [CommandOption("--delay <SECONDS>")]
        [Description("Pause between requests, for free tiers with strict rate limits.")]
        [DefaultValue(0)]
        public int Delay { get; init; }

        public override ValidationResult Validate() =>
            Last > 0 && Delay >= 0 ? ValidationResult.Success() : ValidationResult.Error("--last must be positive and --delay not negative.");
    }

    private sealed record Row(
        string Commit, string Original, bool OriginalValid, string? Generated, bool GeneratedValid,
        int Files, int DiffChars, int Attempts, long InputTokens, long OutputTokens, long TotalMs, string? Error);

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken ct)
    {
        var session = await Session.OpenAsync(settings, requireRepo: true, ct);
        var provider = session.Provider;
        using var client = ChatClientFactory.Create(provider);
        var generator = new CommitMessageGenerator(client, provider, retryDelay: TimeSpan.FromSeconds(settings.Delay));
        var options = new GenerationOptions(session.Notation, session.Config.Language);
        var collector = session.Collector;

        if (!provider.IsLoopback) Ui.Warn($"Sending the diffs to {provider.Host} ({provider.Model}).");

        var rows = new List<Row>();
        foreach (var commit in await session.Git.GetCommitsAsync(settings.Last, ct))
        {
            if (rows.Count > 0 && settings.Delay > 0) await Task.Delay(TimeSpan.FromSeconds(settings.Delay), ct);

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var snapshot = await collector.CollectAsync(DiffSource.Commit(commit.Sha, commit.Parent), ct);
            var sha = commit.Sha[..7];
            var subject = commit.Message.Split('\n')[0];
            if (snapshot.Files.Count == 0)
            {
                Ui.Dim($"{sha} skipped: no visible files");
                continue;
            }

            var originalValid = MessageValidator.Validate(commit.Message, session.Notation).Count == 0;
            var row = new Row(sha, subject, originalValid, null, false, snapshot.Files.Count, snapshot.DiffChars, 0, 0, 0, 0, null);
            try
            {
                var result = await Ui.SpinAsync($"{sha} {subject}", () => generator.GenerateAsync(snapshot, options, ct));
                row = row with
                {
                    Generated = result.Message, GeneratedValid = result.IsValid, Attempts = result.Attempts,
                    InputTokens = result.InputTokens, OutputTokens = result.OutputTokens,
                    // without the artificial pause before a correction
                    TotalMs = stopwatch.ElapsedMilliseconds - (result.Attempts - 1) * settings.Delay * 1000L,
                    Error = result.CorrectionError is { } e ? $"correction failed: {e}" : null,
                };
                Ui.Info($"{sha}  {subject}\n      -> {result.Message.Split('\n')[0]}");
            }
            catch (LlmException ex)
            {
                row = row with { Error = ex.Message, TotalMs = stopwatch.ElapsedMilliseconds };
                Ui.Error($"{sha}: {ex.Message}");
            }
            rows.Add(row);
        }

        Directory.CreateDirectory(settings.Out);
        await File.WriteAllLinesAsync(Path.Combine(settings.Out, "replay.jsonl"), rows.Select(r => JsonSerializer.Serialize(r, UsageLog.Json)), ct);
        await File.WriteAllTextAsync(Path.Combine(settings.Out, "replay.md"), Report(session, rows), ct);

        Ui.Table("Metric", "Value", Summary(session, rows));
        Ui.Success($"Saved to {Path.GetFullPath(settings.Out)}");
        return rows.Any(r => r.Generated is not null) ? ExitCodes.Ok : ExitCodes.Error;
    }

    private static (string Label, string Value)[] Summary(Session session, List<Row> rows)
    {
        var done = rows.Where(r => r.Generated is not null).ToList();
        var (input, output) = (done.Sum(r => r.InputTokens), done.Sum(r => r.OutputTokens));
        var count = Math.Max(1, done.Count);
        return
        [
            ("Commits", $"{rows.Count} ({rows.Count - done.Count} failed)"),
            ("Original follows the notation", $"{rows.Count(r => r.OriginalValid)}/{rows.Count}"),
            ("Generated follows the notation", $"{done.Count(r => r.GeneratedValid)}/{done.Count}"),
            ("Needed a corrective retry", $"{done.Count(r => r.Attempts > 1)}/{done.Count}"),
            ("Time per message, median / max", $"{UsageStats.Median(done.Select(r => r.TotalMs / 1000.0)) ?? 0:0.0} s / {done.Select(r => r.TotalMs / 1000.0).DefaultIfEmpty().Max():0.0} s"),
            ("Tokens per message, average", $"{input / count} in / {output / count} out"),
            ("Total cost", session.Provider.Cost(input, output) is { } cost ? $"${cost:0.0000}" : "unknown"),
        ];
    }

    private static string Report(Session session, List<Row> rows)
    {
        static string Cell(string text) => text.Split('\n')[0].Replace("|", "\\|");

        var sb = new StringBuilder();
        sb.AppendLine($"# Replay: {session.RepoName}").AppendLine();
        sb.AppendLine($"{DateTimeOffset.Now:yyyy-MM-dd HH:mm}, model `{session.Provider.Model}` at `{session.Provider.Host}`, notation `{session.Notation.Style}`.").AppendLine();
        sb.AppendLine("| Metric | Value |").AppendLine("| --- | --- |");
        foreach (var (label, value) in Summary(session, rows)) sb.AppendLine($"| {label} | {value} |");
        sb.AppendLine().AppendLine("| Commit | Files | Original subject | Generated subject | Valid | Time |").AppendLine("| --- | ---: | --- | --- | --- | ---: |");
        foreach (var r in rows)
            sb.AppendLine($"| `{r.Commit}` | {r.Files} | {Cell(r.Original)} | {Cell(r.Generated ?? $"error: {r.Error}")} | {(r.GeneratedValid ? "yes" : "no")} | {r.TotalMs / 1000.0:0.0} s |");
        return sb.ToString();
    }
}
