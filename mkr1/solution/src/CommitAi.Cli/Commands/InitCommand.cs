using System.ComponentModel;
using CommitAi.Core.Config;
using CommitAi.Core.Git;
using Spectre.Console.Cli;

namespace CommitAi.Cli.Commands;

internal sealed class InitCommand : AsyncCommand<InitCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandOption("--global")]
        [Description("Create the user config (provider profiles) instead of the project files.")]
        public bool Global { get; init; }

        [CommandOption("--force")]
        [Description("Overwrite files that already exist.")]
        public bool Force { get; init; }
    }

    internal const string ProjectTemplate = """
        {
          // Per-project settings for commitai. Commit this file so the whole team shares the notation.
          // Provider settings (URL, model, key) are NOT read from here, only from the user config and environment.

          "notation": {
            // conventional | gitmoji | simple | custom
            "style": "conventional",

            // Added to the rules of the chosen style (or the only rules when the style is "custom").
            "rules": [
              // "Use the Jira key from the branch name as the scope, e.g. fix(ABC-123): ...",
            ],

            // Optional overrides of the style:
            // "pattern": "^(feat|fix|chore)(\\([a-z-]+\\))?: .+",
            // "maxSubjectLength": 72,
            // "allowBody": true
          },

          "language": "English",

          // Extra ignore patterns (gitignore syntax). More patterns can go in .commitai-ignore.
          "ignore": [],

          // How much of the diff is sent to the model.
          "limits": { "maxTotalChars": 12000, "maxCharsPerFile": 3000, "contextLines": 2 },

          // Send the subjects of the last N commits as a style reference (0 = off).
          "recentCommitsForStyle": 0
        }
        """;

    internal const string GlobalTemplate = """
        {
          // User-level commitai settings. Keys belong in environment variables, not here.

          // Built in: openai (OPENAI_API_KEY), gemini (GEMINI_API_KEY), groq (GROQ_API_KEY),
          //           openrouter (OPENROUTER_API_KEY), pollinations (no key), ollama (local).
          "defaultProfile": "openai",

          // Override a built-in profile or add any other OpenAI-compatible server.
          "profiles": {
            // "openai": { "model": "gpt-6-luna", "timeoutSeconds": 60 },
            // "work": {
            //   "baseUrl": "https://llm.example.com/v1",
            //   "model": "my-model",
            //   "apiKeyEnv": "WORK_LLM_KEY",
            //   "inputPricePer1M": 0.1,
            //   "outputPricePer1M": 0.5
            // }
          },

          "redactSecrets": true,
          "logging": { "enabled": true, "includeMessages": true }
        }
        """;

    private const string IgnoreTemplate = """
        # Files commitai should not look at (gitignore syntax).
        # They stay staged and are committed normally; the model just never sees them.
        # Built-in defaults already hide .env files, keys, lock files and *.min.js.
        """;

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken ct)
    {
        if (settings.Global)
        {
            WriteFile(ConfigLoader.GlobalConfigPath, GlobalTemplate, settings.Force);
            return ExitCodes.Ok;
        }

        var root = await new GitService(Directory.GetCurrentDirectory()).GetRepoRootAsync(ct);
        WriteFile(Path.Combine(root, ConfigLoader.ProjectFileName), ProjectTemplate, settings.Force);
        WriteFile(Path.Combine(root, ConfigLoader.IgnoreFileName), IgnoreTemplate, settings.Force);
        return ExitCodes.Ok;
    }

    private static void WriteFile(string path, string content, bool force)
    {
        if (File.Exists(path) && !force)
        {
            Ui.Warn($"Skipped {path} (already exists; use --force to overwrite)");
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content + Environment.NewLine);
        Ui.Success($"Created {path}");
    }
}
