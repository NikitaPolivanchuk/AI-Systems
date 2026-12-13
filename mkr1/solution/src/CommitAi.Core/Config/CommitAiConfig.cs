using System.Text.Json;

namespace CommitAi.Core.Config;

/// <summary>Effective configuration after merging built-in defaults, global config and project config.</summary>
public sealed class CommitAiConfig
{
    /// <summary>User profiles. They extend or override the built-in <see cref="ProviderPresets"/>.</summary>
    public Dictionary<string, ProviderConfig> Profiles { get; set; } = new();
    public string? DefaultProfile { get; set; }
    public NotationConfig Notation { get; set; } = new();
    public string Language { get; set; } = "English";
    public bool UseDefaultIgnores { get; set; } = true;
    /// <summary>Replace tokens, passwords and private keys found in the diff before sending it. User config only.</summary>
    public bool RedactSecrets { get; set; } = true;
    public List<string> Ignore { get; set; } = [];
    public LimitsConfig Limits { get; set; } = new();
    /// <summary>How many recent commit subjects to send as a style reference (0 = none).</summary>
    public int RecentCommitsForStyle { get; set; }
    public LoggingConfig Logging { get; set; } = new();
}

/// <summary>Connection settings for an OpenAI-compatible chat completions endpoint. All fields optional so profiles can overlay each other.</summary>
public sealed class ProviderConfig
{
    public string? BaseUrl { get; set; }
    public string? Model { get; set; }
    /// <summary>Literal token. Only honoured in the user's global config, never in a project config.</summary>
    public string? ApiKey { get; set; }
    /// <summary>Name of the environment variable that holds the token (default COMMITAI_API_KEY).</summary>
    public string? ApiKeyEnv { get; set; }
    /// <summary>Not sent unless set: current OpenAI models reject the parameter.</summary>
    public double? Temperature { get; set; }
    public int? TimeoutSeconds { get; set; }
    /// <summary>When true (default for remote hosts) the tool stops early if no key is set.</summary>
    public bool? RequiresApiKey { get; set; }
    /// <summary>USD per million tokens, used only to report the cost of a run.</summary>
    public decimal? InputPricePer1M { get; set; }
    public decimal? OutputPricePer1M { get; set; }
}

public sealed class NotationConfig
{
    /// <summary>conventional | gitmoji | simple | custom</summary>
    public string Style { get; set; } = "conventional";
    public string? Description { get; set; }
    /// <summary>Extra rules appended to the rules of the chosen style.</summary>
    public List<string>? Rules { get; set; }
    /// <summary>Extra examples appended to the examples of the chosen style.</summary>
    public List<string>? Examples { get; set; }
    /// <summary>Regex the subject line must match. Overrides the style's own pattern.</summary>
    public string? Pattern { get; set; }
    public int? MaxSubjectLength { get; set; }
    public bool? AllowBody { get; set; }
}

public sealed class LimitsConfig
{
    public int MaxTotalChars { get; set; } = 12000;
    public int MaxCharsPerFile { get; set; } = 3000;
    public int ContextLines { get; set; } = 2;
}

public sealed class LoggingConfig
{
    public bool Enabled { get; set; } = true;
    /// <summary>Path of the JSONL usage log. Only honoured in the global config.</summary>
    public string? Path { get; set; }
    public bool IncludeMessages { get; set; } = true;
}

public static class ConfigJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };
}

public sealed class ConfigException(string message, Exception? inner = null) : Exception(message, inner);
