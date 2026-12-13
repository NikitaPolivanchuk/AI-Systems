using System.Net;
using System.Text;
using System.Text.Json;
using CommitAi.Core.Config;
using CommitAi.Core.Llm;
using Microsoft.Extensions.AI;

namespace CommitAi.Tests;

/// <summary>The real OpenAI SDK against a local HTTP server: checks what actually goes over the wire.</summary>
public sealed class HttpTests : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly ResolvedProvider _provider;

    public HttpTests()
    {
        for (var port = Random.Shared.Next(20000, 60000); ; port++)
        {
            try
            {
                _listener.Prefixes.Clear();
                _listener.Prefixes.Add($"http://localhost:{port}/");
                _listener.Start();
                _provider = ProviderResolver.Resolve(new(), null,
                    new() { BaseUrl = $"http://localhost:{port}/v1", Model = "m" }, name => name == "COMMITAI_API_KEY" ? "test-key" : null);
                return;
            }
            catch (HttpListenerException) { /* port taken, try the next one */ }
        }
    }

    private async Task<(string Path, string? Auth, JsonElement Body)> RespondAsync(int status, string json)
    {
        var context = await _listener.GetContextAsync();
        using var body = await JsonDocument.ParseAsync(context.Request.InputStream);
        var seen = (context.Request.Url!.AbsolutePath, context.Request.Headers["Authorization"], body.RootElement.Clone());
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(json));
        context.Response.Close();
        return seen;
    }

    private const string Success = """
        {"id":"1","object":"chat.completion","created":1,"model":"m","usage":{"prompt_tokens":7,"completion_tokens":2,"total_tokens":9},
         "choices":[{"index":0,"finish_reason":"stop","message":{"role":"assistant","content":"fix: a"}}]}
        """;

    [Fact]
    public async Task Speaks_the_chat_completions_protocol_and_omits_temperature()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = ChatClientFactory.Create(_provider);
        var server = RespondAsync(200, Success);
        var response = await client.GetResponseAsync("hi", cancellationToken: ct);
        var (path, auth, body) = await server;

        Assert.Equal(("/v1/chat/completions", "Bearer test-key"), (path, auth));
        Assert.Equal("m", body.GetProperty("model").GetString());
        Assert.False(body.TryGetProperty("temperature", out _));
        Assert.Equal(("fix: a", 7L), (response.Text, response.Usage!.InputTokenCount!.Value));
    }

    [Fact]
    public async Task Rate_limit_is_retried()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = ChatClientFactory.Create(_provider);
        var server = Task.Run(async () => { await RespondAsync(429, "{}"); await RespondAsync(200, Success); }, ct);
        Assert.Equal("fix: a", (await client.GetResponseAsync("hi", cancellationToken: ct)).Text);
        await server;
    }

    [Fact]
    public async Task Rejected_key_gives_a_hint()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = ChatClientFactory.Create(_provider);
        var server = RespondAsync(401, """{"error":{"message":"bad key"}}""");
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => client.GetResponseAsync("hi", cancellationToken: ct));
        await server;
        Assert.Contains("COMMITAI_API_KEY", LlmErrors.Translate(ex, _provider).Message);
    }

    public void Dispose() => _listener.Close();
}
