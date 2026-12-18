using Frappe.Geo.Application.Ports;
using Frappe.Geo.Infrastructure.Addresses.Georef;
using Frappe.Geo.Infrastructure.Addresses.Google;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace Frappe.Geo.IntegrationTests;

/// <summary>
/// How the HTTP client of each outside service is built. The tests of this module put their own wire in place of the
/// network, so no request of theirs can show a redirect being refused: this reads what a host is told to build.
/// </summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
public sealed class ProviderClientTests(GeoApp app)
{
    [Test]
    [Arguments(nameof(IGoogleAddresses))]
    [Arguments(nameof(IGeorefAddresses))]
    [Arguments(nameof(IOfficialHolidays))]
    public async Task ClientOfAnOutsideService_IsBuiltNotToFollowARedirect(string client)
    {
        var options = app.Services.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(client);
        using Probe builder = new(app.Services);

        // Every step that configures the client runs in its order; the handlers of the network it names are kept.
        List<SocketsHttpHandler> network = [];
        foreach (var step in options.HttpMessageHandlerBuilderActions)
        {
            step(builder);
            if (builder.PrimaryHandler is SocketsHttpHandler sockets && !network.Contains(sockets))
                network.Add(sockets);
        }

        await Assert.That(network.Count).IsGreaterThanOrEqualTo(1);
        await Assert.That(network.All(handler => !handler.AllowAutoRedirect)).IsTrue();
    }

    private sealed class Probe(IServiceProvider services) : HttpMessageHandlerBuilder, IDisposable
    {
        public override string? Name { get; set; }

        public override HttpMessageHandler PrimaryHandler { get; set; } = new HttpClientHandler();

        public override IList<DelegatingHandler> AdditionalHandlers { get; } = [];

        public override IServiceProvider Services => services;

        public override HttpMessageHandler Build() => PrimaryHandler;

        public void Dispose() => PrimaryHandler.Dispose();
    }
}
