using CommitAi.Core.Filtering;

namespace CommitAi.Tests;

public sealed class FilteringTests
{
    [Theory]
    [InlineData("*.meta", "Assets/Player.cs.meta", true)]
    [InlineData("*.meta", "Assets/meta.cs", false)]
    [InlineData("Library/", "Library/cache/a.bin", true)]
    [InlineData("/build", "src/build/a.txt", false)]
    [InlineData("docs/**/*.png", "docs/a/b/c.png", true)]
    public void Follows_gitignore_syntax(string pattern, string path, bool ignored) =>
        Assert.Equal(ignored, new IgnoreMatcher([pattern]).IsIgnored(path));

    [Fact]
    public void Later_rule_can_include_a_file_again()
    {
        var matcher = new IgnoreMatcher(["# comment", "", "*.json", "!config.json"]);
        Assert.True(matcher.IsIgnored("a/data.json"));
        Assert.False(matcher.IsIgnored("a/config.json"));
    }

    [Theory]
    [InlineData(".env")]
    [InlineData("api/.env.production")]
    [InlineData("certs/server.key")]
    public void Secret_files_are_hidden_by_default(string path) =>
        Assert.True(new IgnoreMatcher(IgnoreMatcher.DefaultPatterns).IsIgnored(path));

    // The fake tokens are glued together so that secret scanners do not flag this file.
    [Theory]
    [InlineData("+key = sk-" + "abcdefghijklmnopqrstuvwx")]
    [InlineData("+GITHUB=ghp_" + "abcdefghijklmnopqrstuvwxyz0123456789")]
    [InlineData("+  \"password\": \"hunter2hunter2\"")]
    [InlineData("+-----BEGIN RSA PRIVATE KEY-----\n+MIIabc\n+-----END RSA PRIVATE KEY-----")]
    public void Secrets_are_masked(string diff)
    {
        var (text, count) = SecretRedactor.Redact(diff);
        Assert.Equal(1, count);
        Assert.Contains(SecretRedactor.Mask, text);
    }

    [Theory]
    [InlineData("+var token = GetToken();")]
    [InlineData("+if (password == null) return;")]
    [InlineData("+task-scheduler-configuration-file")]
    public void Ordinary_code_is_left_alone(string diff) => Assert.Equal((diff, 0), SecretRedactor.Redact(diff));
}
