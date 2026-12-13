using CommitAi.Core.Config;

namespace CommitAi.Tests;

public sealed class ConfigTests
{
    private static ResolvedProvider Resolve(
        string? profile = null, CommitAiConfig? config = null, ProviderConfig? cli = null, params (string Key, string Value)[] env) =>
        ProviderResolver.Resolve(config ?? new(), profile, cli, name => env.FirstOrDefault(e => e.Key == name).Value);

    [Fact]
    public void Cloud_preset_works_without_a_config_file()
    {
        var p = Resolve(env: ("OPENAI_API_KEY", "k"));
        Assert.Equal("api.openai.com", p.Host);
        Assert.Equal("k", p.ApiKey);
        Assert.Null(p.Temperature);
        p.EnsureUsable();
    }

    [Fact]
    public void Missing_key_names_the_variable_to_set()
    {
        var ex = Assert.Throws<ConfigException>(() => Resolve("groq").EnsureUsable());
        Assert.Contains("GROQ_API_KEY", ex.Message);
    }

    [Theory]
    [InlineData("pollinations")]
    [InlineData("ollama")]
    public void Keyless_presets_need_no_key(string profile) => Resolve(profile).EnsureUsable();

    [Fact]
    public void Key_of_a_profile_is_not_sent_to_an_overridden_url()
    {
        var p = Resolve(cli: new() { BaseUrl = "https://example.com/v1" }, env: ("OPENAI_API_KEY", "secret"));
        Assert.Null(p.ApiKey);
    }

    [Fact]
    public void Command_line_beats_environment_which_beats_the_user_profile()
    {
        var config = new CommitAiConfig { Profiles = { ["openai"] = new() { Model = "from-file" } } };
        Assert.Equal("from-file", Resolve(config: config).Model);
        Assert.Equal("from-env", Resolve(config: config, env: ("COMMITAI_MODEL", "from-env")).Model);
        Assert.Equal("from-cli", Resolve(config: config, cli: new() { Model = "from-cli" }, env: ("COMMITAI_MODEL", "from-env")).Model);
    }

    [Fact]
    public void Cost_is_unknown_for_a_model_other_than_the_priced_one()
    {
        Assert.Equal(0.6m, Resolve().Cost(1_000_000, 1_000_000));
        Assert.Null(Resolve(cli: new() { Model = "other" }).Cost(1, 1));
    }

    [Fact]
    public void Unknown_profile_lists_the_available_ones() =>
        Assert.Contains("gemini", Assert.Throws<ConfigException>(() => Resolve("nope")).Message);
}
