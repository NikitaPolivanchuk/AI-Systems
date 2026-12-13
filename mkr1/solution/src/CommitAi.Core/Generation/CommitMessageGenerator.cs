using System.ClientModel;
using System.Diagnostics;
using CommitAi.Core.Config;
using CommitAi.Core.Git;
using CommitAi.Core.Llm;
using Microsoft.Extensions.AI;

namespace CommitAi.Core.Generation;

public sealed record GenerationResult(
    string Message,
    IReadOnlyList<string> Problems,
    int Attempts,
    long InputTokens,
    long OutputTokens,
    TimeSpan LlmTime)
{
    public bool IsValid => Problems.Count == 0;

    /// <summary>Set when the message is invalid and the request to correct it failed.</summary>
    public string? CorrectionError { get; init; }
}

/// <summary>Prompt -> model -> clean -> validate, with one corrective retry when the notation is violated.</summary>
public sealed class CommitMessageGenerator(IChatClient client, ResolvedProvider provider, int maxAttempts = 2, TimeSpan retryDelay = default)
{
    public async Task<GenerationResult> GenerateAsync(DiffSnapshot snapshot, GenerationOptions options, CancellationToken ct = default)
    {
        var messages = PromptBuilder.Build(snapshot, options).ToList();
        var chatOptions = new ChatOptions { Temperature = (float?)provider.Temperature };
        var stopwatch = Stopwatch.StartNew();
        long input = 0, output = 0;
        GenerationResult? draft = null;

        for (var attempt = 1; ; attempt++)
        {
            ChatResponse response;
            try
            {
                response = await AskAsync(messages, chatOptions, ct);
            }
            catch (LlmException ex) when (draft is not null)
            {
                // The correction failed (e.g. a rate limit): an imperfect draft beats an error.
                return draft with { CorrectionError = ex.Message };
            }
            input += response.Usage?.InputTokenCount ?? 0;
            output += response.Usage?.OutputTokenCount ?? 0;

            var message = MessageCleaner.Clean(response.Text);
            var problems = MessageValidator.Validate(message, options.Notation);
            draft = new GenerationResult(message, problems, attempt, input, output, stopwatch.Elapsed);
            if (draft.IsValid || attempt >= maxAttempts) return draft;

            // Show the model its own answer and what is wrong with it.
            messages.Add(new ChatMessage(ChatRole.Assistant, message));
            messages.Add(new ChatMessage(ChatRole.User,
                "That message breaks the rules:\n" + string.Join('\n', problems.Select(p => $"- {p}")) +
                "\nRewrite it so it follows every rule. Output only the corrected commit message."));
            if (retryDelay > TimeSpan.Zero) await Task.Delay(retryDelay, ct);
        }
    }

    private async Task<ChatResponse> AskAsync(List<ChatMessage> messages, ChatOptions options, CancellationToken ct)
    {
        try
        {
            return await client.GetResponseAsync(messages, options, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
                                   ex is ClientResultException or HttpRequestException or AggregateException or OperationCanceledException or IOException)
        {
            throw LlmErrors.Translate(ex, provider);
        }
    }
}
