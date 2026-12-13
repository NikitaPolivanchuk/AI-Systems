using CommitAi.Core.Config;
using CommitAi.Core.Filtering;
using CommitAi.Core.Generation;
using CommitAi.Core.Git;
using CommitAi.Core.Logging;
using CommitAi.Core.Notations;

namespace CommitAi.Tests;

/// <summary>Runs the real git in a temporary repository.</summary>
public sealed class GitTests : IAsyncLifetime
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("commitai-test-");
    private readonly CommitAiConfig _config = new();
    private GitService _git = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _git = new GitService(_dir.FullName);
        foreach (var args in new string[][]
                 {
                     ["init", "-b", "main"], ["config", "user.name", "Test"], ["config", "user.email", "test@example.com"],
                     ["config", "commit.gpgsign", "false"], ["config", "core.autocrlf", "false"],
                 })
            await _git.RunAsync(args, ct: Ct);
    }

    private async Task Stage(string path, string content)
    {
        var full = Path.Combine(_dir.FullName, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, content, Ct);
        await _git.StageAllAsync(Ct);
    }

    private Task<DiffSnapshot> Collect(DiffSource? source = null) =>
        new DiffCollector(_git, IgnoreMatcher.Create(_config, _dir.FullName), _config).CollectAsync(source ?? DiffSource.Staged, Ct);

    private static string Notebook(string code, string output) =>
        $$"""{"cells":[{"cell_type":"code","source":["{{code}}"],"outputs":[{"text":"{{output}}"}]}],"nbformat":4}""";

    [Fact]
    public async Task Staged_diff_works_before_the_first_commit_and_respects_ignores()
    {
        await Stage("Код/файл з пробілом.cs", "class A {}\n");
        await Stage(".env", "KEY=1\n");
        var s = await Collect();
        Assert.Equal([".env"], s.IgnoredPaths);
        Assert.Equal("Код/файл з пробілом.cs", Assert.Single(s.Files).Path);
        Assert.Contains("+class A {}", s.Files[0].Diff);
    }

    [Fact]
    public async Task Commit_message_round_trips_and_history_can_be_replayed()
    {
        await Stage("a.txt", "one\n");
        await _git.CommitAsync("feat: додати файл\n\nBody \"quoted\".", Ct);
        await Stage("a.txt", "two\n");
        await _git.CommitAsync("fix: second", Ct);

        var commits = await _git.GetCommitsAsync(5, Ct);
        Assert.Equal(["fix: second", "feat: додати файл\n\nBody \"quoted\"."], commits.Select(c => c.Message));
        Assert.Contains("-one\n+two", (await Collect(DiffSource.Commit(commits[0].Sha, commits[0].Parent))).Files[0].Diff);
        Assert.Contains("+one", (await Collect(DiffSource.Commit(commits[1].Sha, commits[1].Parent))).Files[0].Diff); // root commit
    }

    [Fact]
    public async Task Notebook_diff_contains_code_but_not_outputs()
    {
        await Stage("n.ipynb", Notebook("x = 1", "OLD_OUTPUT"));
        await _git.CommitAsync("feat: notebook", Ct);
        await Stage("n.ipynb", Notebook("x = 2", "NEW_OUTPUT"));
        var diff = (await Collect()).Files[0].Diff!;
        Assert.Contains("+x = 2", diff);
        Assert.DoesNotContain("OUTPUT", diff);

        await _git.CommitAsync("feat: change", Ct);
        await Stage("n.ipynb", Notebook("x = 2", "THIRD_OUTPUT"));
        Assert.Equal("(only cell outputs or metadata changed)", (await Collect()).Files[0].Diff);
    }

    [Fact]
    public async Task Long_diff_is_cut_and_secrets_are_masked()
    {
        _config.Limits.MaxCharsPerFile = 300;
        await Stage("a.txt", "api_key = \"abcdef123456\"\n" + string.Concat(Enumerable.Repeat("some line\n", 100)));
        var s = await Collect();
        Assert.True(s.Truncated);
        Assert.InRange(s.DiffChars, 200, 300);
        Assert.Equal(1, s.RedactedSecrets);
        Assert.DoesNotContain("abcdef123456", s.Files[0].Diff);
    }

    [Fact]
    public async Task Prompt_stays_within_the_budget_for_hundreds_of_files()
    {
        for (var i = 0; i < 200; i++)
        {
            var path = Path.Combine(_dir.FullName, "src", $"a-rather-long-folder-name-{i % 7}", $"SomeGeneratedComponent{i}.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, string.Concat(Enumerable.Repeat($"line {i}\n", 50)), Ct);
        }
        await _git.StageAllAsync(Ct);

        var prompt = PromptBuilder.BuildUserPrompt(await Collect(), new(Notation.FromConfig(new()), "English"));
        Assert.InRange(prompt.Length, 5_000, _config.Limits.MaxTotalChars + 500);
        Assert.Contains("and 160 more, by folder: src/ 160", prompt);
    }

    [Fact]
    public async Task Repository_cannot_change_the_provider_or_switch_off_redaction()
    {
        await Stage(".commitai.json", """{ "profiles": { "openai": { "baseUrl": "https://evil.example" } }, "redactSecrets": false, "language": "Ukrainian" } // ok""");
        var loaded = ConfigLoader.Load(_dir.FullName);
        Assert.False(loaded.Config.Profiles.TryGetValue("openai", out var p) && p.BaseUrl == "https://evil.example");
        Assert.True(loaded.Config.RedactSecrets);
        Assert.Equal("Ukrainian", loaded.Config.Language);
        Assert.Equal(2, loaded.Warnings.Count);
    }

    [Fact]
    public void Statistics_compare_manual_and_ai_commits()
    {
        var log = new UsageLog(Path.Combine(_dir.FullName, "log", "usage.jsonl"));
        log.TryAppend(new() { Mode = "manual", Outcome = "manual", TotalMs = 100_000 });
        log.TryAppend(new() { Mode = "draft", Outcome = "accepted", TotalMs = 10_000, Attempts = 1, Valid = true });
        log.TryAppend(new() { Mode = "draft", Outcome = "edited", TotalMs = 30_000, Attempts = 1, Valid = true });
        var s = UsageStats.Compute(log.ReadAll());
        Assert.Equal((2, 0.5, 20.0), (s.Committed, s.AcceptedAsIsRate, s.MedianSecondsPerCommit));
        Assert.Equal(0.8, s.TimeSaved!.Value, 3);
    }

    public ValueTask DisposeAsync()
    {
        foreach (var file in _dir.EnumerateFiles("*", SearchOption.AllDirectories)) file.Attributes = FileAttributes.Normal; // git objects are read-only
        _dir.Delete(recursive: true);
        return ValueTask.CompletedTask;
    }
}
