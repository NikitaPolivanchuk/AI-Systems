using System.ClientModel;
using System.Text;
using OpenAI;
using OpenAI.Chat;

namespace AiCommit;

public sealed class LlmClient
{
    private readonly ChatClient _chat;
    private readonly string _baseUrl;
    private readonly string _model;

    public LlmClient(string baseUrl, string model, TimeSpan timeout)
    {
        _baseUrl = baseUrl;
        _model = model;
        var options = new OpenAIClientOptions { Endpoint = new Uri(baseUrl), NetworkTimeout = timeout };
        _chat = new ChatClient(model, new ApiKeyCredential("local"), options);
    }

    public async Task<string> CompleteAsync(
        IEnumerable<ChatMessage> messages, int maxTokens, float temperature,
        Action<string>? onToken, CancellationToken ct)
    {
        var options = new ChatCompletionOptions
        {
            Temperature = temperature,
            MaxOutputTokenCount = maxTokens
        };
        
        var sb = new StringBuilder();
        try
        {
            await foreach (var update in _chat.CompleteChatStreamingAsync(messages, options, ct))
            {
                foreach (var part in update.ContentUpdate)
                {
                    if (string.IsNullOrEmpty(part.Text)) continue;
                    sb.Append(part.Text);
                    onToken?.Invoke(part.Text);
                }
            }
        }
        catch (ClientResultException e) when (e.Status == 404)
        {
            throw new UserFacingException($"Model '{_model}' was not found on the server. Try: ollama pull {_model}",
                e);
        }
        catch (ClientResultException e) when 
            (e.Status == 0 
            || e.InnerException is HttpRequestException or OperationCanceledException)
        {
            throw e.InnerException is OperationCanceledException 
                ? Timeout(e) 
                : Unreachable(e);
        }
        catch (ClientResultException e)
        {
            throw new UserFacingException($"The server returned an error ({e.Status}): {e.Message}", e);
        }
        catch (HttpRequestException e)
        {
            throw Unreachable(e);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw Timeout(e);
        }

        return sb.ToString();
    }

    private UserFacingException Unreachable(Exception e) =>
        new($"Cannot reach {_baseUrl}. Is the server running? (Ollama: `ollama serve`)", e);

    private static UserFacingException Timeout(Exception e) =>
        new("The request timed out. Try a smaller diff or raise --timeout.", e);
}
