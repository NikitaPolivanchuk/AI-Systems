using System.Diagnostics;
using CommitAi.Core.Llm;
using Microsoft.Extensions.AI;
using Spectre.Console.Cli;

namespace CommitAi.Cli.Commands;

internal sealed class CheckCommand : AsyncCommand<ProviderSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, ProviderSettings settings, CancellationToken ct)
    {
        var provider = (await Session.OpenAsync(settings, requireRepo: false, ct)).Provider;
        using var client = ChatClientFactory.Create(provider, maxRetries: 0);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var response = await Ui.SpinAsync($"Asking {provider.Model}…", () => client.GetResponseAsync("Reply with the single word: pong", cancellationToken: ct));
            Ui.Success($"OK: {provider.Host} answered \"{response.Text.Trim()}\" in {stopwatch.Elapsed.TotalSeconds:0.0} s (model {response.ModelId ?? provider.Model}).");
            return ExitCodes.Ok;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            throw LlmErrors.Translate(ex, provider);
        }
    }
}
