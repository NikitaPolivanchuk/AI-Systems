using CommitAi.Core.Config;
using CommitAi.Core.Generation;
using CommitAi.Core.Git;
using CommitAi.Core.Llm;
using CommitAi.Core.Notations;
using Microsoft.Extensions.AI;

namespace CommitAi.Tests;

public sealed class GenerationTests
{
    private static readonly Notation Conventional = Notation.FromConfig(new());
    private static readonly DiffSnapshot Snapshot = new(1, [new("a.cs", 'M', 1, 1, false, "@@ -1 +1 @@\n-a\n+b")], [], "main", []);
    private static readonly ResolvedProvider Provider = ProviderResolver.Resolve(new(), "pollinations", null, _ => null);

    /// <summary>Returns the given answers in order; null means a network failure.</summary>
    private sealed class ScriptedClient(params string?[] answers) : IChatClient
    {
        public List<List<ChatMessage>> Requests { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Requests.Add(messages.ToList());
            var answer = answers[Requests.Count - 1] ?? throw new HttpRequestException("boom");
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, answer))
            {
                Usage = new UsageDetails { InputTokenCount = 10, OutputTokenCount = 5 },
            });
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    private static Task<GenerationResult> Generate(ScriptedClient client) =>
        new CommitMessageGenerator(client, Provider).GenerateAsync(Snapshot, new(Conventional, "English"), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Valid_answer_needs_one_request()
    {
        var result = await Generate(new("```\nfix: rename a to b\n```"));
        Assert.Equal(("fix: rename a to b", true, 1), (result.Message, result.IsValid, result.Attempts));
    }

    [Fact]
    public async Task Invalid_answer_is_corrected_and_tokens_are_summed()
    {
        var client = new ScriptedClient("Renamed stuff", "fix: rename a to b");
        var result = await Generate(client);
        Assert.Equal((true, 2, 20L), (result.IsValid, result.Attempts, result.InputTokens));
        Assert.Contains("breaks the rules", client.Requests[1][^1].Text);
    }

    [Fact]
    public async Task Draft_survives_when_the_correction_request_fails()
    {
        var result = await Generate(new("Renamed stuff", null));
        Assert.Equal(("Renamed stuff", false), (result.Message, result.IsValid));
        Assert.Contains("boom", result.CorrectionError);
    }

    [Fact]
    public async Task First_failure_becomes_a_readable_error() =>
        Assert.Contains("Cannot reach", (await Assert.ThrowsAsync<LlmException>(() => Generate(new((string?)null)))).Message);

    [Theory]
    [InlineData("<think>hmm</think>\nfix: a", "fix: a")]
    [InlineData("\"fix: a\"", "fix: a")]
    [InlineData("Here is the commit message: fix: a", "fix: a")]
    [InlineData("fix: use `a` instead of `b`", "fix: use `a` instead of `b`")]
    public void Decoration_is_removed(string raw, string clean) => Assert.Equal(clean, MessageCleaner.Clean(raw));

    [Theory]
    [InlineData("feat(auth)!: drop v1 tokens", true)]
    [InlineData("feat: add x\n\nBecause y.", true)]
    [InlineData("feat: add x\nno blank line", false)]
    [InlineData("Add lab 6", false)]
    [InlineData("", false)]
    public void Conventional_commits_are_validated(string message, bool valid) =>
        Assert.Equal(valid, MessageValidator.Validate(message, Conventional).Count == 0);

    [Theory]
    [InlineData("gitmoji", "✨ Add x", true)]
    [InlineData("gitmoji", "Add x", false)]
    [InlineData("simple", "Add x", true)]
    public void Other_notations_are_validated(string style, string message, bool valid) =>
        Assert.Equal(valid, MessageValidator.Validate(message, Notation.FromConfig(new() { Style = style })).Count == 0);
}
