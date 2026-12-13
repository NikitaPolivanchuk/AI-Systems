using System.Diagnostics;
using CommitAi.Core.Config;
using CommitAi.Core.Generation;
using CommitAi.Core.Git;
using CommitAi.Core.Logging;
using Spectre.Console.Cli;

namespace CommitAi.Cli.Commands;

/// <summary>Measures the "before" side: from opening the diff to the finished manual commit.</summary>
internal sealed class BaselineCommand : AsyncCommand<EmptyCommandSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, EmptyCommandSettings settings, CancellationToken ct)
    {
        var session = await Session.OpenAsync(new ProviderSettings(), requireRepo: true, ct);
        var files = await session.Git.GetChangedFilesAsync(DiffSource.Staged, ct);
        if (files.Count == 0)
        {
            Ui.Error("Nothing is staged. Stage your changes with 'git add' first.");
            return ExitCodes.NothingToDescribe;
        }

        Ui.Info("The timer is running. Review the diff and write the message in the editor as you normally would.");
        var stopwatch = Stopwatch.StartNew();
        if (await session.Git.CommitWithEditorAsync(message: null, ct) != 0)
        {
            Ui.Warn("Commit aborted, nothing recorded.");
            return ExitCodes.Error;
        }

        var elapsed = stopwatch.ElapsedMilliseconds;
        var message = await session.Git.GetHeadMessageAsync(ct);
        var saved = session.Log.TryAppend(new UsageRecord
        {
            Repo = session.RepoName, Mode = "manual", Outcome = "manual", Files = files.Count, TotalMs = elapsed,
            Valid = MessageValidator.Validate(message, session.Notation).Count == 0,
            Message = session.Config.Logging.IncludeMessages ? message : null,
        });
        if (!saved) throw new ConfigException($"Could not write the usage log {session.Log.Path}.");
        Ui.Success($"Manual commit took {elapsed / 1000.0:0.0} s. Compare with 'commitai stats'.");
        return ExitCodes.Ok;
    }
}
