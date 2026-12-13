using System.Text.Json;
using System.Text.Json.Serialization;
using CommitAi.Core.Config;

namespace CommitAi.Core.Logging;

/// <summary>One run of the tool. The diff itself is never logged; the commit message is, unless disabled.</summary>
public sealed record UsageRecord
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;
    public string Repo { get; init; } = string.Empty;
    /// <summary>draft | auto | dry-run | manual (a commit written by hand and timed with 'baseline')</summary>
    public string Mode { get; init; } = string.Empty;
    public string? Profile { get; init; }
    public string? Model { get; init; }
    public int Files { get; init; }
    public int IgnoredFiles { get; init; }
    public int RedactedSecrets { get; init; }
    public int DiffChars { get; init; }
    public long InputTokens { get; init; }
    public long OutputTokens { get; init; }
    public decimal? CostUsd { get; init; }
    public long LlmMs { get; init; }
    /// <summary>Wall-clock time from the start of the command to the commit, including reading and deciding.</summary>
    public long TotalMs { get; init; }
    public int Attempts { get; init; }
    public int Regenerations { get; init; }
    public bool Valid { get; init; }
    /// <summary>accepted | edited | auto | printed | rejected | failed | cancelled | manual</summary>
    public string Outcome { get; init; } = string.Empty;
    /// <summary>The commit message that ended up in git (or was printed).</summary>
    public string? Message { get; init; }
    /// <summary>What the model originally produced, when that is not what was committed.</summary>
    public string? Generated { get; init; }
    public string? Error { get; init; }
}

public sealed class UsageLog(string path)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string Path { get; } = path;

    public static UsageLog FromConfig(LoggingConfig config, Func<string, string?> env) =>
        new(env("COMMITAI_LOG") is { Length: > 0 } fromEnv
            ? fromEnv
            : config.Path ?? System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "commitai", "usage.jsonl"));

    /// <summary>Logging must never break a commit, so I/O errors are reported through the return value.</summary>
    public bool TryAppend(UsageRecord record)
    {
        try
        {
            if (System.IO.Path.GetDirectoryName(Path) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
            File.AppendAllText(Path, JsonSerializer.Serialize(record, Json) + Environment.NewLine);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public IReadOnlyList<UsageRecord> ReadAll()
    {
        if (!File.Exists(Path)) return [];
        var records = new List<UsageRecord>();
        foreach (var line in File.ReadLines(Path).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            try
            {
                if (JsonSerializer.Deserialize<UsageRecord>(line, Json) is { } record) records.Add(record);
            }
            catch (JsonException) { /* skip a corrupt line */ }
        }
        return records;
    }
}

public sealed record UsageStats(
    int Runs,
    int AcceptedAsIs,
    int Edited,
    int AutoCommitted,
    int Failed,
    double ValidRate,
    double AvgRegenerations,
    double? MedianLlmSeconds,
    double? MedianSecondsPerCommit,
    int ManualCommits,
    double? MedianManualSeconds,
    double AvgInputTokens,
    double AvgOutputTokens,
    decimal TotalCostUsd,
    int RunsWithUnknownCost)
{
    public int Committed => AcceptedAsIs + Edited + AutoCommitted;

    /// <summary>Share of drafted commits accepted without edits; null until there is at least one.</summary>
    public double? AcceptedAsIsRate => AcceptedAsIs + Edited == 0 ? null : (double)AcceptedAsIs / (AcceptedAsIs + Edited);

    /// <summary>Share of time saved against the manual baseline; null until both have been measured.</summary>
    public double? TimeSaved => MedianSecondsPerCommit is { } ai && MedianManualSeconds is { } manual and > 0 ? 1 - ai / manual : null;

    public static UsageStats Compute(IReadOnlyList<UsageRecord> records)
    {
        var manual = records.Where(r => r.Mode == "manual").ToList();
        var runs = records.Where(r => r.Mode != "manual").ToList();
        var generated = runs.Where(r => r.Attempts > 0).ToList();
        var committed = runs.Where(r => r.Outcome is "accepted" or "edited" or "auto").ToList();

        return new UsageStats(
            runs.Count,
            runs.Count(r => r.Outcome == "accepted"),
            runs.Count(r => r.Outcome == "edited"),
            runs.Count(r => r.Outcome == "auto"),
            runs.Count(r => r.Outcome == "failed"),
            generated.Count == 0 ? 0 : (double)generated.Count(r => r.Valid) / generated.Count,
            generated.Select(r => (double)r.Regenerations).DefaultIfEmpty().Average(),
            Median(generated.Select(r => r.LlmMs / 1000.0)),
            Median(committed.Select(r => r.TotalMs / 1000.0)),
            manual.Count,
            Median(manual.Select(r => r.TotalMs / 1000.0)),
            generated.Select(r => (double)r.InputTokens).DefaultIfEmpty().Average(),
            generated.Select(r => (double)r.OutputTokens).DefaultIfEmpty().Average(),
            generated.Sum(r => r.CostUsd ?? 0),
            generated.Count(r => r.CostUsd is null));
    }

    /// <summary>The median is used because one commit left open during a coffee break would ruin an average.</summary>
    public static double? Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        if (sorted.Count == 0) return null;
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
