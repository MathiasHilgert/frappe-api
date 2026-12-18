using System.Collections.Concurrent;
using Frappe.Platform.Dependencies;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>
/// Takes the default retries off the clients a module asked to be called once, and leaves them a breaker. It runs
/// after every other configuration of a client, so the default handler is there to be taken off.
/// </summary>
internal sealed class SingleAttemptClients(IOptions<GatewayCalls> calls)
    : IPostConfigureOptions<HttpClientFactoryOptions>
{
    // One breaker per client, for as long as the host runs: a handler lives minutes, what a breaker learnt must not
    // leave with it.
    private readonly ConcurrentDictionary<string, ResiliencePipeline<HttpResponseMessage>> _breakers = new(
        StringComparer.Ordinal
    );

    public void PostConfigure(string? name, HttpClientFactoryOptions options)
    {
        if (name is null || !calls.Value.AskedOnce.Contains(name))
            return;

        options.HttpMessageHandlerBuilderActions.Add(builder =>
        {
            for (var index = builder.AdditionalHandlers.Count - 1; index >= 0; index--)
            {
                if (builder.AdditionalHandlers[index] is ResilienceHandler)
                    builder.AdditionalHandlers.RemoveAt(index);
            }

            builder.AdditionalHandlers.Add(new ResilienceHandler(_breakers.GetOrAdd(name, Breaker)));
        });
    }

    private static ResiliencePipeline<HttpResponseMessage> Breaker(string name) =>
        new ResiliencePipelineBuilder<HttpResponseMessage> { Name = $"{name}-once" }
            .AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions())
            .Build();
}
