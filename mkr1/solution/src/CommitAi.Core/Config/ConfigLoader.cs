using System.Text.Json;
using System.Text.Json.Nodes;

namespace CommitAi.Core.Config;

public sealed record LoadedConfig(CommitAiConfig Config, IReadOnlyList<string> Sources, IReadOnlyList<string> Warnings);

public static class ConfigLoader
{
    public const string ProjectFileName = ".commitai.json";
    public const string IgnoreFileName = ".commitai-ignore";

    /// <summary>~/.config/commitai/config.json on Linux/macOS, %APPDATA%\commitai\config.json on Windows. Override with COMMITAI_CONFIG.</summary>
    public static string GlobalConfigPath
    {
        get
        {
            var overridden = Environment.GetEnvironmentVariable("COMMITAI_CONFIG");
            if (!string.IsNullOrWhiteSpace(overridden)) return overridden;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "commitai", "config.json");
        }
    }

    // Keys a repository must not control: a cloned repo could otherwise redirect your code to its own server
    // make the tool write files wherever it likes, or switch off secret redaction.
    private static readonly string[] ProjectForbiddenKeys = ["provider", "profiles", "defaultProfile", "logging", "redactSecrets"];

    public static LoadedConfig Load(string? repoRoot)
    {
        var sources = new List<string>();
        var warnings = new List<string>();
        var merged = new JsonObject();

        var global = ReadObject(GlobalConfigPath);
        if (global != null)
        {
            DeepMerge(merged, global);
            sources.Add(GlobalConfigPath);
        }

        if (repoRoot != null)
        {
            var projectPath = Path.Combine(repoRoot, ProjectFileName);
            var project = ReadObject(projectPath);
            if (project != null)
            {
                foreach (var key in ProjectForbiddenKeys)
                {
                    var existing = project.Select(kv => kv.Key).FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
                    if (existing != null)
                    {
                        project.Remove(existing);
                        warnings.Add($"Ignored '{key}' in {ProjectFileName}: provider, logging and redaction settings are only read from your user config ({GlobalConfigPath}) or environment variables.");
                    }
                }
                DeepMerge(merged, project);
                sources.Add(projectPath);
            }
        }

        CommitAiConfig config;
        try
        {
            config = merged.Deserialize<CommitAiConfig>(ConfigJson.Options) ?? new CommitAiConfig();
        }
        catch (JsonException ex)
        {
            throw new ConfigException($"Invalid configuration: {ex.Message}", ex);
        }

        return new LoadedConfig(config, sources, warnings);
    }

    private static JsonObject? ReadObject(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var node = JsonNode.Parse(
                File.ReadAllText(path),
                nodeOptions: null,
                documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return node as JsonObject ?? throw new ConfigException($"{path}: the top-level value must be a JSON object.");
        }
        catch (JsonException ex)
        {
            throw new ConfigException($"{path}: invalid JSON ({ex.Message})", ex);
        }
    }

    private static void DeepMerge(JsonObject target, JsonObject source)
    {
        foreach (var (key, value) in source.ToList())
        {
            // Compare keys case-insensitively so "Provider" and "provider" merge into one entry.
            var existingKey = target.Select(kv => kv.Key).FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) ?? key;
            if (value is JsonObject sourceObj && target[existingKey] is JsonObject targetObj)
                DeepMerge(targetObj, sourceObj);
            else
                target[existingKey] = value?.DeepClone();
        }
    }
}
