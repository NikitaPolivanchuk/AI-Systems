using CommitAi.Core.Config;
using CommitAi.Core.Filtering;
using Spectre.Console.Cli;

namespace CommitAi.Cli.Commands;

internal sealed class ConfigCommand : AsyncCommand<MessageSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, MessageSettings settings, CancellationToken ct)
    {
        var session = await Session.OpenAsync(settings, requireRepo: false, ct);
        var (root, config, provider, notation) = session;

        static string Found(string path) => $"{path} ({(File.Exists(path) ? "found" : "not found")})";
        var key = provider.ApiKey is not null ? "set" : provider.RequiresApiKey ? $"MISSING: set {provider.ApiKeyEnv}" : "not needed";

        Ui.Table("Setting", "Value",
        [
            ("User config", Found(ConfigLoader.GlobalConfigPath)),
            ("Project config", root is null ? "(not inside a git repository)" : Found(Path.Combine(root, ConfigLoader.ProjectFileName))),
            ("Ignore file", root is null ? "-" : Found(Path.Combine(root, ConfigLoader.IgnoreFileName))),
            ("Profile", provider.ProfileName),
            ("URL", $"{provider.BaseUrl} ({(provider.IsLoopback ? "local" : "remote: the diff leaves this machine")})"),
            ("Model", provider.Model),
            ("API key", key),
            ("Timeout / temperature", $"{provider.Timeout.TotalSeconds:0} s / {provider.Temperature?.ToString() ?? "model default"}"),
            ("Price per 1M tokens", provider.InputPricePer1M is null ? "unknown" : $"${provider.InputPricePer1M} in / ${provider.OutputPricePer1M} out"),
            ("Notation", $"{notation.Style}, max {notation.MaxSubjectLength} chars, body {(notation.AllowBody ? "allowed" : "not allowed")}"),
            ("Subject pattern", notation.SubjectPattern?.ToString() ?? "(none)"),
            ("Language", config.Language),
            ("Ignored", string.Join(", ", (config.UseDefaultIgnores ? IgnoreMatcher.DefaultPatterns : []).Concat(config.Ignore))),
            ("Secret redaction", config.RedactSecrets ? "on" : "OFF"),
            ("Usage log", $"{session.Log.Path} ({(config.Logging.Enabled ? "on" : "off")})"),
        ]);
        return ExitCodes.Ok;
    }
}
