namespace CommitAi.Core.Config;

public sealed record ResolvedProvider(
    string ProfileName,
    Uri BaseUrl,
    string Model,
    string? ApiKey,
    string ApiKeyEnv,
    bool RequiresApiKey,
    double? Temperature,
    TimeSpan Timeout,
    decimal? InputPricePer1M,
    decimal? OutputPricePer1M)
{
    public string Host => BaseUrl.Host;

    /// <summary>True only for loopback addresses: the diff never leaves this machine.</summary>
    public bool IsLoopback => BaseUrl.IsLoopback;

    /// <summary>Null when the price of the model is unknown.</summary>
    public decimal? Cost(long inputTokens, long outputTokens) =>
        InputPricePer1M is { } input && OutputPricePer1M is { } output
            ? (inputTokens * input + outputTokens * output) / 1_000_000m
            : null;

    public void EnsureUsable()
    {
        if (RequiresApiKey && ApiKey is null)
            throw new ConfigException(
                $"No API key for '{ProfileName}' ({Host}). Set the {ApiKeyEnv} environment variable, " +
                $"or choose another profile with --profile ({string.Join(", ", ProviderPresets.All.Keys)}).");
    }
}

public static class ProviderResolver
{
    public const string FallbackApiKeyEnv = "COMMITAI_API_KEY";

    /// <summary>
    /// Precedence, lowest to highest: built-in preset, the user's profile of the same name,
    /// COMMITAI_BASE_URL / COMMITAI_MODEL, command-line options.
    /// </summary>
    public static ResolvedProvider Resolve(CommitAiConfig config, string? cliProfile, ProviderConfig? cli, Func<string, string?> env)
    {
        var name = NullIfBlank(cliProfile) ?? NullIfBlank(env("COMMITAI_PROFILE")) ?? NullIfBlank(config.DefaultProfile) ?? ProviderPresets.Default;

        var preset = ProviderPresets.All.GetValueOrDefault(name);
        var custom = config.Profiles.FirstOrDefault(p => string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
        if (preset is null && custom is null)
            throw new ConfigException(
                $"Profile '{name}' not found. Available: {string.Join(", ", ProviderPresets.All.Keys.Union(config.Profiles.Keys, StringComparer.OrdinalIgnoreCase))}.");

        var profile = Overlay(preset ?? new(), custom ?? new());
        var overrides = Overlay(
            new ProviderConfig { BaseUrl = NullIfBlank(env("COMMITAI_BASE_URL")), Model = NullIfBlank(env("COMMITAI_MODEL")) },
            cli ?? new());
        var effective = Overlay(profile, overrides);

        var url = effective.BaseUrl?.Trim().TrimEnd('/')
                  ?? throw new ConfigException($"Profile '{name}' has no baseUrl.");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new ConfigException($"Invalid provider URL '{url}'. Expected something like https://api.openai.com/v1.");

        // A profile's key belongs to the profile's host. When the URL is overridden, only the generic variable is used,
        // so that e.g. OPENAI_API_KEY is never sent to some other server.
        var urlOverridden = overrides.BaseUrl is not null;
        var keyEnv = urlOverridden ? FallbackApiKeyEnv : NullIfBlank(effective.ApiKeyEnv) ?? FallbackApiKeyEnv;
        var key = NullIfBlank(env(keyEnv)) ?? NullIfBlank(env(FallbackApiKeyEnv)) ?? (urlOverridden ? null : NullIfBlank(effective.ApiKey));

        // The preset's price is only valid for the preset's own model and host.
        var priceKnown = overrides is { BaseUrl: null, Model: null }
                         && (custom?.Model is null || custom.InputPricePer1M is not null);

        return new ResolvedProvider(
            name,
            uri,
            NullIfBlank(effective.Model) ?? throw new ConfigException($"Profile '{name}' has no model. Set it in the config or pass --model."),
            key,
            keyEnv,
            !urlOverridden && !uri.IsLoopback && (effective.RequiresApiKey ?? true),
            effective.Temperature,
            TimeSpan.FromSeconds(Math.Max(1, effective.TimeoutSeconds ?? 60)),
            priceKnown ? effective.InputPricePer1M : null,
            priceKnown ? effective.OutputPricePer1M : null);
    }

    private static ProviderConfig Overlay(ProviderConfig below, ProviderConfig top) => new()
    {
        BaseUrl = top.BaseUrl ?? below.BaseUrl,
        Model = top.Model ?? below.Model,
        ApiKey = top.ApiKey ?? below.ApiKey,
        ApiKeyEnv = top.ApiKeyEnv ?? below.ApiKeyEnv,
        RequiresApiKey = top.RequiresApiKey ?? below.RequiresApiKey,
        Temperature = top.Temperature ?? below.Temperature,
        TimeoutSeconds = top.TimeoutSeconds ?? below.TimeoutSeconds,
        InputPricePer1M = top.InputPricePer1M ?? below.InputPricePer1M,
        OutputPricePer1M = top.OutputPricePer1M ?? below.OutputPricePer1M,
    };

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
