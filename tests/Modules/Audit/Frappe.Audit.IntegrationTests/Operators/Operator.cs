using System.Globalization;
using System.Text.Json;
using Frappe.Audit.Infrastructure;
using Frappe.Hosting.Defaults;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Modules;
using Frappe.Translations.Infrastructure;
using Frappe.Widgets.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Frappe.Audit.IntegrationTests.Operators;

/// <summary>Somebody who runs the platform, on the server, with a command of the Jobs host.</summary>
internal static class Operator
{
    /// <summary>Runs one as Eva, who says why. Gives how the process ended and each line it showed.</summary>
    public static async Task<(int Exit, IReadOnlyList<string> Lines)> RunAsync(this AuditApp app, params string[] args)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(app.Settings);
        builder.AddFrappeDefaults(HostRole.Jobs);
        builder.AddModules([new AuditModule(), new WidgetsModule(), new TranslationsModule()]);
        // The tenants of the tests, which the real host asks to the module that owns them.
        builder.Services.AddSingleton(app.Services.GetRequiredService<ITenantDirectory>());
        using var host = builder.Build();
        await using var output = new StringWriter(CultureInfo.InvariantCulture);
        var exit = await OperatorCommands.RunAsync(
            host,
            [.. args, "--by", "Eva", "--reason", "Ana called on Monday"],
            CancellationToken.None,
            output
        );
        return (exit, output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>The entries a command showed.</summary>
    public static async Task<IReadOnlyList<JsonElement>> ShowAsync(this AuditApp app, params string[] args)
    {
        var (exit, lines) = await app.RunAsync(args);
        return exit == 0
            ? [.. lines.Select(line => JsonSerializer.Deserialize<JsonElement>(line))]
            : throw new InvalidOperationException($"'{args[0]}' ended with {exit}.");
    }
}
