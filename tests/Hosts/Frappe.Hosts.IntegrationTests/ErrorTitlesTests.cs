using System.Collections;
using System.Globalization;
using Frappe.Api;
using Frappe.Hosting.Defaults.Internal.Http;
using Frappe.Platform.Http;
using Frappe.Platform.Modules;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests;

[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class ErrorTitlesTests(HostsApp app)
{
    /// <summary>No module writes a line for it: what it says of its errors is found by its name.</summary>
    [Test]
    public async Task Api_TellsTheErrorsOfEveryModuleItLoads_AsTheModuleSaysThem()
    {
        await using var host = new HostFactory<ApiHost>(app);
        var titles = host.Services.GetRequiredService<ErrorTitles>();
        var spanish = CultureInfo.GetCultureInfo("es");

        foreach (var module in host.Services.GetServices<ModuleDescriptor>())
        {
            var code = $"{module.Name}.sample.not_found";
            var said = module
                .TextFiles("ErrorTexts")
                .SelectMany(file =>
                    file.GetResourceSet(spanish, createIfNotExists: true, tryParents: false)!.OfType<DictionaryEntry>()
                )
                .ToDictionary(text => (string)text.Key, text => (string)text.Value!, StringComparer.Ordinal);

            await Assert.That(module.TextFiles("ErrorTexts")).Count().IsEqualTo(1).Because(module.Name);
            foreach (var (known, title) in said)
                await Assert.That(titles.Of(known, StatusCodes.Status409Conflict, "es")).IsEqualTo(title);

            // One nobody wrote is still told, by its status.
            await Assert
                .That(titles.Of(code, StatusCodes.Status404NotFound, "es"))
                .IsEqualTo(ProblemTitles.Of(code: null, StatusCodes.Status404NotFound, "es"));
        }
    }
}
