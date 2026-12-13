using CommitAi.Cli;
using CommitAi.Cli.Commands;
using CommitAi.Core.Config;
using CommitAi.Core.Git;
using CommitAi.Core.Llm;
using Spectre.Console.Cli;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // let the command clean up and write its log record
    cancellation.Cancel();
};

var app = new CommandApp<GenerateCommand>();
app.Configure(config =>
{
    config.SetApplicationName("commitai");
    config.SetApplicationVersion(typeof(GenerateCommand).Assembly.GetName().Version!.ToString(3));
    config.UseStrictParsing();

    config.AddExample("--all");
    config.AddExample("--auto", "--profile", "groq");
    config.AddExample("--dry-run", "--language", "Ukrainian");

    config.AddCommand<InitCommand>("init").WithDescription("Create .commitai.json and .commitai-ignore here, or the user config with --global.");
    config.AddCommand<ConfigCommand>("config").WithDescription("Show the effective configuration (the key is never printed).");
    config.AddCommand<CheckCommand>("check").WithDescription("Send a tiny request to verify the URL, key and model.");
    config.AddCommand<BaselineCommand>("baseline").WithDescription("Time a commit written by hand, to compare with the AI ones.");
    config.AddCommand<StatsCommand>("stats").WithDescription("Summarise the local usage log.");
    config.AddCommand<ReplayCommand>("replay").WithDescription("Generate messages for existing commits and compare with the originals. Changes nothing in git.");

    config.SetExceptionHandler((ex, _) =>
    {
        switch (ex)
        {
            case OperationCanceledException:
                Ui.Warn("Cancelled.");
                return ExitCodes.Cancelled;
            case ConfigException or GitException or LlmException or CommandAppException:
                Ui.Error(ex.Message);
                return ExitCodes.Error;
            default:
                Ui.Error($"Unexpected {ex}");
                return ExitCodes.Error;
        }
    });
});
return await app.RunAsync(args, cancellation.Token);
