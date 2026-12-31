using System.Globalization;
using Frappe.Branches.Infrastructure;
using Frappe.Businesses.Contracts;
using Frappe.Geo.Infrastructure;
using Frappe.Hosting.Defaults;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Modules;
using Frappe.Translations.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Frappe.Branches.IntegrationTests.Support;

/// <summary>What whoever runs the platform writes.</summary>
internal static class SupportSteps
{
    /// <summary>Runs one as Eva. Gives how the process ended and each line it showed.</summary>
    public static async Task<(int Exit, IReadOnlyList<string> Lines)> RunOperatorAsync(
        this BranchesApp app,
        TenantId business,
        string command,
        params string[] options
    )
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(app.Settings);
        builder.AddFrappeDefaults(HostRole.Jobs);
        builder.AddModules([new BranchesModule(), new GeoModule(), new TranslationsModule()]);
        builder.Services.AddSingleton(app.Businesses);
        builder.Services.AddScoped<IBusinessesFacade, KnownBusinesses.Facade>();
        builder.Services.AddSingleton<IIdentityFacade>(app.People);
        builder.Services.AddSingleton(app.Services.GetRequiredService<ITenantDirectory>());
        using var host = builder.Build();
        await using var output = new StringWriter(CultureInfo.InvariantCulture);
        var exit = await OperatorCommands.RunAsync(
            host,
            [command, .. options, "--tenant", $"{business}", "--by", "Eva", "--reason", "Ana called on Monday"],
            CancellationToken.None,
            output
        );
        return (exit, output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }
}
