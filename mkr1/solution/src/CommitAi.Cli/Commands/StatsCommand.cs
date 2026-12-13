using Spectre.Console;
using CommitAi.Core.Config;
using CommitAi.Core.Logging;
using Spectre.Console.Cli;

namespace CommitAi.Cli.Commands;

internal sealed class StatsCommand : Command<EmptyCommandSettings>
{
    public override int Execute(CommandContext context, EmptyCommandSettings settings, CancellationToken ct)
    {
        // Logging settings come from the user config only, so no repository is needed.
        var log = UsageLog.FromConfig(ConfigLoader.Load(repoRoot: null).Config.Logging, Environment.GetEnvironmentVariable);
        var records = log.ReadAll();
        if (records.Count == 0)
        {
            Ui.Warn($"No usage recorded yet ({log.Path}).");
            return ExitCodes.Ok;
        }

        var s = UsageStats.Compute(records);
        static string Seconds(double? value) => value is { } v ? $"{v:0.0} s" : "not measured";
        static string Percent(double? value) => value is { } v ? $"{v * 100:0}%" : "not measured";

        Ui.Out.WriteLine($"{records.Min(r => r.Timestamp):yyyy-MM-dd} to {records.Max(r => r.Timestamp):yyyy-MM-dd}, {log.Path}");
        Ui.Table("Metric", "Value",
        [
            ("AI runs", $"{s.Runs} ({s.Failed} failed)"),
            ("Commits made", $"{s.Committed} (accepted {s.AcceptedAsIs}, edited {s.Edited}, auto {s.AutoCommitted})"),
            ("Accepted without edits", Percent(s.AcceptedAsIsRate)),
            ("Follows the notation", Percent(s.ValidRate)),
            ("Regenerations per run", $"{s.AvgRegenerations:0.00}"),
            ("Model time, median", Seconds(s.MedianLlmSeconds)),
            ("Time per AI commit, median", Seconds(s.MedianSecondsPerCommit)),
            ("Time per manual commit, median", $"{Seconds(s.MedianManualSeconds)} ({s.ManualCommits} timed with 'baseline')"),
            ("Time saved", Percent(s.TimeSaved)),
            ("Tokens per run", $"{s.AvgInputTokens:0} in / {s.AvgOutputTokens:0} out"),
            ("Total cost", $"${s.TotalCostUsd:0.0000}" + (s.RunsWithUnknownCost > 0 ? $" (+ {s.RunsWithUnknownCost} run(s) with unknown price)" : "")),
        ]);
        return ExitCodes.Ok;
    }
}
