using Frappe.Api;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace Frappe.Hosts.IntegrationTests;

[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class HttpClientTests(HostsApp app)
{
    [Test]
    public async Task EveryRegisteredHttpClient_HasAResilienceHandler()
    {
        List<string> names = [];
        await using var host = new HostFactory<ApiHost>(app, configure: services =>
            names.AddRange(
                services
                    .Select(service => service.ImplementationInstance)
                    .OfType<ConfigureNamedOptions<HttpClientFactoryOptions>>()
                    .Select(options => options.Name)
                    .OfType<string>()
            )
        );
        var handlers = host.Services.GetRequiredService<IHttpMessageHandlerFactory>();

        var bare = names.Distinct(StringComparer.Ordinal).Where(name => !IsResilient(handlers.CreateHandler(name)));

        await Assert.That(names).Contains("ICalibrationGateway");
        await Assert.That(bare.ToArray()).IsEmpty();
        // A client nobody named yet gets it too: the defaults apply to every one.
        await Assert.That(IsResilient(handlers.CreateHandler("a-client-added-tomorrow"))).IsTrue();
    }

    private static bool IsResilient(HttpMessageHandler? handler)
    {
        for (var current = handler; current is not null; current = (current as DelegatingHandler)?.InnerHandler)
        {
            if (current is ResilienceHandler)
                return true;
        }

        return false;
    }
}
