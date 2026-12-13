using System.ClientModel;
using System.ClientModel.Primitives;
using CommitAi.Core.Config;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;

namespace CommitAi.Core.Llm;

public sealed class LlmException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Official OpenAI SDK behind the Microsoft.Extensions.AI <see cref="IChatClient"/> abstraction. The endpoint is
/// configurable, so every server that implements /chat/completions works. The SDK retries 408/429/5xx with backoff.
/// </summary>
public static class ChatClientFactory
{
    public static IChatClient Create(ResolvedProvider provider, int maxRetries = 3)
    {
        provider.EnsureUsable();
        var options = new OpenAIClientOptions
        {
            Endpoint = provider.BaseUrl,
            NetworkTimeout = provider.Timeout,
            RetryPolicy = new ClientRetryPolicy(maxRetries),
        };
        // Keyless servers ignore the key, but the SDK refuses an empty one.
        var credential = new ApiKeyCredential(provider.ApiKey ?? "not-needed");
        return new ChatClient(provider.Model, credential, options).AsIChatClient();
    }
}

/// <summary>Turns SDK exceptions into messages that tell the user what to do next.</summary>
public static class LlmErrors
{
    public static LlmException Translate(Exception ex, ResolvedProvider provider)
    {
        if (ex is AggregateException { InnerExceptions: [.., var last] }) ex = last;

        if (ex is ClientResultException { Status: > 0 } api)
        {
            var hint = api.Status switch
            {
                401 or 403 => $" Check the API key in {provider.ApiKeyEnv}.",
                404 => $" Check the model name ('{provider.Model}') and the URL ({provider.BaseUrl}).",
                402 or 429 => " The rate limit or quota is exhausted: wait, or switch with --profile.",
                _ => string.Empty,
            };
            return new LlmException($"{provider.Host} returned {api.Status}: {Shorten(api.Message)}{hint}", ex);
        }

        if (ex is OperationCanceledException)
            return new LlmException($"{provider.Model} did not answer within {provider.Timeout.TotalSeconds:0}s. Raise timeoutSeconds in the profile or send a smaller diff.", ex);

        return new LlmException($"Cannot reach {provider.BaseUrl} ({Shorten((ex.InnerException ?? ex).Message)}).", ex);
    }

    private static string Shorten(string text)
    {
        var line = string.Join(' ', text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return line.Length <= 300 ? line : line[..300] + "…";
    }
}
