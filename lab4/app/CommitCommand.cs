using System.ComponentModel;
using System.Text;
using Spectre.Console;
using Spectre.Console.Cli;
using Spectre.Console.Rendering;

namespace AiCommit;

public sealed class CommitSettings : CommandSettings
{
    [CommandOption("--base-url")]
    [Description("OpenAI-compatible API address, including /v1")]
    [DefaultValue("http://localhost:11434/v1")]
    public string BaseUrl { get; init; } = "http://localhost:11434/v1";

    [CommandOption("-m|--model")]
    [DefaultValue("qwen3:8b")]
    public string Model { get; init; } = "qwen3:8b";

    [CommandOption("--temperature")]
    [DefaultValue(0.2f)]
    public float Temperature { get; init; } = 0.2f;

    [CommandOption("--max-tokens")]
    [Description("Limit for the generated message. Also protects against endless loops.")]
    [DefaultValue(200)]
    public int MaxTokens { get; init; } = 200;

    [CommandOption("--context")]
    [Description("Context length the server runs with (used to size the diff budget)")]
    [DefaultValue(8192)]
    public int Context { get; init; } = 8192;

    [CommandOption("--timeout")]
    [Description("Request timeout in seconds")]
    [DefaultValue(120)]
    public int TimeoutSeconds { get; init; } = 120;

    [CommandOption("--dry-run")]
    [Description("Print the message without committing")]
    public bool DryRun { get; init; }

    [CommandOption("-y|--yes")]
    [Description("Commit without asking")]
    public bool Yes { get; init; }
}

public sealed class CommitCommand : AsyncCommand<CommitSettings>
{
    public override async Task<int> ExecuteAsync(
        CommandContext context, CommitSettings s, CancellationToken ct)
    {
        try
        {
            using var git = new GitService(Environment.CurrentDirectory);
            var changes = git.GetStagedChanges();
            if (changes.Count == 0)
                throw new UserFacingException("Nothing is staged. Run `git add <files>` first.");
            
            var budget = Math.Max(1000, s.Context - 1500 - s.MaxTokens);
            var generator = new CommitMessageGenerator(
                new LlmClient(s.BaseUrl, s.Model, TimeSpan.FromSeconds(s.TimeoutSeconds)),
                new DiffProcessor(),
                new GenerationOptions(budget, s.MaxTokens, s.Temperature));

            string? hint = null;
            while (true)
            {
                var result = await RunLiveAsync(generator, changes, hint, ct);
                foreach (var p in result.Problems)
                    AnsiConsole.MarkupLineInterpolated($"[yellow]warning:[/] {p}");
                if (s.DryRun) return 0;

                var choice = s.Yes ? "Commit" : AnsiConsole.Prompt(
                    new SelectionPrompt<string>().Title("What next?")
                        .AddChoices("Commit", "Regenerate", "Regenerate with a hint", "Quit"));

                switch (choice)
                {
                    case "Commit":
                        await git.CommitAsync(result.Message, ct);
                        AnsiConsole.MarkupLine("[green]Committed.[/]");
                        return 0;
                    case "Regenerate with a hint":
                        hint = AnsiConsole.Ask<string>("Hint:");
                        break;
                    case "Regenerate":
                        hint = null;
                        break;
                    default:
                        return 0;
                }
            }
        }
        catch (UserFacingException ex)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]{ex.Message}[/]");
            return 1;
        }
    }

    private static async Task<GenerationResult> RunLiveAsync(
        CommitMessageGenerator generator, IReadOnlyList<FileChange> changes,
        string? hint, CancellationToken ct)
    {
        var status = "Starting…";
        var text = new StringBuilder();
        GenerationResult? result = null;

        IRenderable Render() => new Panel(new Rows(
                new Markup($"[grey]{Markup.Escape(status)}[/]"),
                new Text(text.ToString())))
            .Header("commit message").Expand();

        await AnsiConsole.Live(Render()).StartAsync(async ctx =>
        {
            result = await generator.GenerateAsync(changes, hint,
                onStatus: msg => { status = msg; text.Clear(); ctx.UpdateTarget(Render()); },
                onToken: tok => { text.Append(tok); ctx.UpdateTarget(Render()); },
                ct);
            status = "Done";
            ctx.UpdateTarget(Render());
        });
        return result!;
    }
}
