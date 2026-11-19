using OpenAI.Chat;

namespace AiCommit;

public sealed record GenerationOptions(int DiffBudgetTokens, int MaxTokens, float Temperature);

public sealed record GenerationResult(string Message, IReadOnlyList<string> Problems);

public sealed class CommitMessageGenerator(LlmClient llm, DiffProcessor diffs, GenerationOptions opt)
{
    private const int PerFileTokens = 1500;

    public async Task<GenerationResult> GenerateAsync(
        IReadOnlyList<FileChange> changes, string? hint,
        Action<string> onStatus, Action<string> onToken, CancellationToken ct)
    {
        var prepared = diffs.Prepare(changes);
        var diffText = await BuildDiffTextAsync(prepared, onStatus, ct);
        
        var requiredType = ChangeClassifier.SuggestType(prepared);

        var messages = new List<ChatMessage> { new SystemChatMessage(Prompts.CommitSystem) };
        foreach (var (exDiff, exMessage) in Prompts.Examples)
        {
            messages.Add(new UserChatMessage(Prompts.UserPrompt(exDiff)));
            messages.Add(new AssistantChatMessage(exMessage));
        }
        messages.Add(new UserChatMessage(Prompts.UserPrompt(diffText, hint, requiredType)));

        onStatus("Generating…");
        var message = MessageValidator.Clean(
            await llm.CompleteAsync(messages, opt.MaxTokens, opt.Temperature, onToken, ct));
        if (message.Length == 0)
            throw new UserFacingException("The model returned an empty response. Try regenerating.");

        var problems = MessageValidator.Validate(message, requiredType);
        if (problems.Count == 0) return new(message, problems);
        
        onStatus("Fixing: " + string.Join("; ", problems));
        messages.Add(new AssistantChatMessage(message));
        messages.Add(new UserChatMessage(
            $"That message breaks the rules: {string.Join("; ", problems)}. Rewrite it. Output only the message."));
        var retry = MessageValidator.Clean(
            await llm.CompleteAsync(messages, opt.MaxTokens, opt.Temperature, onToken, ct));
        if (retry.Length == 0) return new(message, problems);
        return new(retry, MessageValidator.Validate(retry, requiredType));
    }

    private async Task<string> BuildDiffTextAsync(
        IReadOnlyList<FileChange> files, Action<string> onStatus, CancellationToken ct)
    {
        var total = files.Sum(f => TokenEstimator.Estimate(f.Patch));
        if (total <= opt.DiffBudgetTokens)
        {
            return string.Join("\n", files.Select(f => f.Patch));
        }
        
        var lines = new List<string>();
        var used = 0;
        for (var i = 0; i < files.Count; i++)
        {
            var f = files[i];
            string line;
            if (f.Omitted)
            {
                line = $"- {f.Patch}";
            }
            else
            {
                onStatus($"Summarizing file {i + 1}/{files.Count}: {f.Path}");
                var summary = await llm.CompleteAsync(
                    [new SystemChatMessage(Prompts.SummarizeSystem),
                     new UserChatMessage(TokenEstimator.Truncate(f.Patch, PerFileTokens))],
                    maxTokens: 120, opt.Temperature, onToken: null, ct);
                line = $"- {f.Path} (+{f.Added}/-{f.Deleted}): {MessageValidator.Clean(summary)}";
            }

            used += TokenEstimator.Estimate(line);
            if (used > opt.DiffBudgetTokens)
            {
                lines.Add($"- ... and {files.Count - i} more files");
                break;
            }
            lines.Add(line);
        }
        return "The diff was too large to show in full. Summaries per file:\n" + string.Join("\n", lines);
    }
}
