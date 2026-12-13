using System.ComponentModel;
using CommitAi.Core.Config;
using CommitAi.Core.Filtering;
using CommitAi.Core.Git;
using CommitAi.Core.Logging;
using CommitAi.Core.Notations;
using Spectre.Console.Cli;

namespace CommitAi.Cli;

internal static class ExitCodes
{
    public const int Ok = 0;
    public const int Error = 1;
    public const int NothingToDescribe = 2;
    public const int InvalidMessage = 3;
    public const int Cancelled = 130;
}

/// <summary>Options that select the provider; shared by every command that talks to a model.</summary>
internal class ProviderSettings : CommandSettings
{
    [CommandOption("-p|--profile <NAME>")]
    [Description("openai (default), gemini, groq, openrouter, pollinations, ollama, or a profile from the user config.")]
    public string? Profile { get; init; }

    [CommandOption("-m|--model <NAME>")]
    [Description("Override the profile's model.")]
    public string? Model { get; init; }

    [CommandOption("-u|--url <URL>")]
    [Description("Any OpenAI-compatible base URL. The key is then read from COMMITAI_API_KEY only.")]
    public string? Url { get; init; }
}

internal class MessageSettings : ProviderSettings
{
    [CommandOption("-s|--style <STYLE>")]
    [Description("conventional, gitmoji, simple or custom.")]
    public string? Style { get; init; }

    [CommandOption("-l|--language <LANGUAGE>")]
    [Description("Language of the message, e.g. English or Ukrainian.")]
    public string? Language { get; init; }
}

/// <summary>Configuration resolved for one command: files, then environment, then command-line options.</summary>
internal sealed record Session(string? Root, CommitAiConfig Config, ResolvedProvider Provider, Notation Notation)
{
    public static async Task<Session> OpenAsync(ProviderSettings settings, bool requireRepo, CancellationToken ct)
    {
        string? root = null;
        try { root = await new GitService(Directory.GetCurrentDirectory()).GetRepoRootAsync(ct); }
        catch (GitException) when (!requireRepo) { /* user-level settings are enough */ }

        var loaded = ConfigLoader.Load(root);
        foreach (var warning in loaded.Warnings) Ui.Warn(warning);

        var config = loaded.Config;
        if (settings is MessageSettings message)
        {
            config.Notation.Style = message.Style ?? config.Notation.Style;
            config.Language = message.Language ?? config.Language;
        }

        var provider = ProviderResolver.Resolve(
            config, settings.Profile, new ProviderConfig { BaseUrl = settings.Url, Model = settings.Model }, Environment.GetEnvironmentVariable);
        return new Session(root, config, provider, Notation.FromConfig(config.Notation));
    }

    // Work from the repository root: git reports paths relative to it.
    public GitService Git => new(Root!);
    public string RepoName => Path.GetFileName(Root!);
    public DiffCollector Collector => new(Git, IgnoreMatcher.Create(Config, Root!), Config);
    public UsageLog Log => UsageLog.FromConfig(Config.Logging, Environment.GetEnvironmentVariable);
}
