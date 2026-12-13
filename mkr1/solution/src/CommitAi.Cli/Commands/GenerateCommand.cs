using System.ComponentModel;
using System.Diagnostics;
using CommitAi.Core.Config;
using CommitAi.Core.Generation;
using CommitAi.Core.Git;
using CommitAi.Core.Llm;
using CommitAi.Core.Logging;
using Spectre.Console.Cli;

namespace CommitAi.Cli.Commands;

[Description("Generate a commit message from the staged diff with an OpenAI-compatible LLM.")]
internal sealed class GenerateCommand : AsyncCommand<GenerateCommand.Settings>
{
    public sealed class Settings : MessageSettings
    {
        [CommandOption("-a|--auto")]
        [Description("Commit without asking. Refuses a message that breaks the notation (exit code 3).")]
        public bool Auto { get; init; }

        [CommandOption("-n|--dry-run")]
        [Description("Only print the message to stdout. Wins over --auto.")]
        public bool DryRun { get; init; }

        [CommandOption("-A|--all")]
        [Description("Stage all changes (git add -A) first.")]
        public bool All { get; init; }

        [CommandOption("-c|--context <TEXT>")]
        [Description("Extra hint for the model, e.g. \"fixes the login bug from #42\".")]
        public string? Context { get; init; }

        [CommandOption("--no-log")]
        [Description("Do not write this run to the usage log.")]
        public bool NoLog { get; init; }

        [CommandOption("-v|--verbose")]
        [Description("Print the prompt that is sent to the model.")]
        public bool Verbose { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken ct)
    {
        var total = Stopwatch.StartNew();
        var session = await Session.OpenAsync(settings, requireRepo: true, ct);
        var (git, provider) = (session.Git, session.Provider);
        using var client = ChatClientFactory.Create(provider); // fails on a missing key before anything is staged

        if (settings.All) await git.StageAllAsync(ct);
        var snapshot = await session.Collector.CollectAsync(DiffSource.Staged, ct);
        if (snapshot.IsEmpty)
        {
            Ui.Error("Nothing is staged. Stage your changes with 'git add', or run 'commitai --all'.");
            return ExitCodes.NothingToDescribe;
        }
        if (snapshot.AllIgnored)
        {
            Ui.Error($"All {snapshot.TotalFiles} staged file(s) match the ignore rules (built-in, {ConfigLoader.ProjectFileName}, {ConfigLoader.IgnoreFileName}), so there is nothing to describe.");
            return ExitCodes.NothingToDescribe;
        }

        // Without a terminal nobody can answer the prompt, so only print.
        var mode = settings.DryRun || (!settings.Auto && Console.IsInputRedirected) ? "dry-run" : settings.Auto ? "auto" : "draft";
        Announce(snapshot, provider);

        var record = new UsageRecord
        {
            Repo = session.RepoName, Mode = mode, Profile = provider.ProfileName, Model = provider.Model,
            Files = snapshot.Files.Count, IgnoredFiles = snapshot.IgnoredPaths.Count,
            RedactedSecrets = snapshot.RedactedSecrets, DiffChars = snapshot.DiffChars,
        };

        int Finish(int exitCode, string outcome, string? message = null, string? generated = null, string? error = null)
        {
            var keep = session.Config.Logging.IncludeMessages;
            if (session.Config.Logging.Enabled && !settings.NoLog && !session.Log.TryAppend(record with
                {
                    Outcome = outcome, TotalMs = total.ElapsedMilliseconds, Error = error,
                    Message = keep ? message : null, Generated = keep ? generated : null,
                    CostUsd = provider.Cost(record.InputTokens, record.OutputTokens),
                }))
                Ui.Warn($"Could not write the usage log {session.Log.Path}.");
            return exitCode;
        }

        async Task<int> Commit(string message, string outcome)
        {
            var commit = await git.CommitAsync(message, ct);
            if (commit.ExitCode != 0)
            {
                Ui.Error($"git commit failed: {(commit.StandardError + commit.StandardOutput).Trim()}");
                return Finish(ExitCodes.Error, "failed", generated: message, error: "git commit failed");
            }
            Console.Out.Write(commit.StandardOutput);
            return Finish(ExitCodes.Ok, outcome, message);
        }

        var generator = new CommitMessageGenerator(client, provider);
        var rejected = new List<string>();
        while (true)
        {
            var options = new GenerationOptions(session.Notation, session.Config.Language, settings.Context, rejected);
            if (settings.Verbose)
                foreach (var m in PromptBuilder.Build(snapshot, options)) Ui.Dim($"--- {m.Role} ---\n{m.Text}");

            GenerationResult result;
            try
            {
                result = await Ui.SpinAsync("Generating commit message…", () => generator.GenerateAsync(snapshot, options, ct));
            }
            catch (LlmException ex)
            {
                Ui.Error(ex.Message);
                Ui.Dim("Your changes are still staged: retry, switch with --profile, or run a plain 'git commit'.");
                return Finish(ExitCodes.Error, "failed", error: ex.Message);
            }
            catch (OperationCanceledException)
            {
                Finish(ExitCodes.Cancelled, "cancelled");
                throw;
            }

            var message = result.Message;
            record = record with
            {
                Attempts = record.Attempts + result.Attempts,
                InputTokens = record.InputTokens + result.InputTokens,
                OutputTokens = record.OutputTokens + result.OutputTokens,
                LlmMs = record.LlmMs + (long)result.LlmTime.TotalMilliseconds,
                Regenerations = rejected.Count,
                Valid = result.IsValid,
            };

            if (mode == "dry-run")
            {
                Console.Out.WriteLine(message);
                ReportProblems(result);
                return Finish(ExitCodes.Ok, "printed", message);
            }

            Ui.Box(message);
            ReportProblems(result);

            if (mode == "auto")
            {
                if (result.IsValid) return await Commit(message, "auto");
                Ui.Error("Not committing a message that breaks the notation. Run without --auto to review it.");
                return Finish(ExitCodes.InvalidMessage, "failed", generated: message, error: string.Join(" ", result.Problems));
            }

            switch (await Ui.ChooseAsync("[A]ccept  [E]dit  [R]egenerate  [Q]uit", "aerq", 'a', 'q', ct))
            {
                case 'a':
                    return await Commit(message, "accepted");

                case 'e':
                    if (await git.CommitWithEditorAsync(message, ct) != 0)
                    {
                        Ui.Warn("Commit aborted.");
                        return Finish(ExitCodes.Error, "rejected", generated: message);
                    }
                    var final = await git.GetHeadMessageAsync(ct);
                    return final == message.Trim()
                        ? Finish(ExitCodes.Ok, "accepted", final)
                        : Finish(ExitCodes.Ok, "edited", final, generated: message);

                case 'r':
                    rejected.Add(message);
                    continue;

                default:
                    Ui.Dim("Nothing committed.");
                    return Finish(ExitCodes.Error, "rejected", generated: message);
            }
        }
    }

    private static void Announce(DiffSnapshot snapshot, ResolvedProvider provider)
    {
        var files = $"{snapshot.Files.Count} file(s), {snapshot.IgnoredPaths.Count} ignored";
        if (provider.IsLoopback) Ui.Dim($"{files} · {provider.Model} on this machine");
        else Ui.Warn($"{files} · sending the diff to {provider.Host} ({provider.Model})");
        if (snapshot.RedactedSecrets > 0)
            Ui.Warn($"Masked {snapshot.RedactedSecrets} possible secret(s) in the prompt. They are still in your commit: check it!");
    }

    private static void ReportProblems(GenerationResult result)
    {
        foreach (var problem in result.Problems) Ui.Warn($"! {problem}");
        if (result.CorrectionError is { } error) Ui.Warn($"! Could not ask the model for a correction: {error}");
    }
}
