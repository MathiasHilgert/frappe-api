using System.Text.Json;
using Frappe.Api;
using Frappe.Geo.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Frappe.Hosts.IntegrationTests;

[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class ContentLanguageTests(HostsApp app)
{
    /// <summary>A language of the catalogue nobody can ask for would be translated, paid and never read.</summary>
    [Test]
    public async Task WhatABusinessWrites_IsReadInEveryLanguageOfTheCatalogue()
    {
        await using var host = new HostFactory<ApiHost>(app);
        var folder = host.Services.GetRequiredService<IHostEnvironment>().ContentRootPath;
        var shipped = new ConfigurationBuilder().SetBasePath(folder).AddJsonFile("appsettings.json").Build();
        await using var file = typeof(GeoModule).Assembly.GetManifestResourceStream("geo/languages.json")!;
        using var catalogue = await JsonDocument.ParseAsync(file);

        var read = shipped.GetSection("Localization:Content").Get<string[]>()!;

        await Assert.That(read).IsEquivalentTo(catalogue.RootElement.EnumerateObject().Select(one => one.Name));
    }
}
