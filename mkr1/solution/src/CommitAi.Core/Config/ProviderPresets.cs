namespace CommitAi.Core.Config;

/// <summary>
/// Profiles that work without any config file: set the API key variable and pass --profile.
/// A profile with the same name in the user config overrides individual fields.
/// </summary>
public static class ProviderPresets
{
    public const string Default = "openai";

    public static readonly IReadOnlyDictionary<string, ProviderConfig> All =
        new Dictionary<string, ProviderConfig>(StringComparer.OrdinalIgnoreCase)
        {
            ["openai"] = new()
            {
                BaseUrl = "https://api.openai.com/v1", Model = "gpt-6-luna", ApiKeyEnv = "OPENAI_API_KEY",
                InputPricePer1M = 0.10m, OutputPricePer1M = 0.50m,
            },
            ["gemini"] = new()
            {
                BaseUrl = "https://generativelanguage.googleapis.com/v1beta/openai", Model = "gemini-3.8-flash", ApiKeyEnv = "GEMINI_API_KEY",
            },
            ["groq"] = new()
            {
                BaseUrl = "https://api.groq.com/openai/v1", Model = "openai/gpt-oss-20b", ApiKeyEnv = "GROQ_API_KEY",
            },
            ["openrouter"] = new()
            {
                BaseUrl = "https://openrouter.ai/api/v1", Model = "openai/gpt-6-luna", ApiKeyEnv = "OPENROUTER_API_KEY",
                InputPricePer1M = 0.10m, OutputPricePer1M = 0.50m,
            },
            // Public keyless endpoint: for demos and open-source code only.
            ["pollinations"] = new()
            {
                BaseUrl = "https://text.pollinations.ai/openai", Model = "openai-fast", RequiresApiKey = false,
                InputPricePer1M = 0m, OutputPricePer1M = 0m,
            },
            ["ollama"] = new()
            {
                BaseUrl = "http://localhost:11434/v1", Model = "qwen3:8b", RequiresApiKey = false,
                InputPricePer1M = 0m, OutputPricePer1M = 0m,
            },
        };
}
