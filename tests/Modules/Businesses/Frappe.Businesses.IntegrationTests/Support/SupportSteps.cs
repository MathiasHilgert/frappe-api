using System.Globalization;
using System.Text.Json;
using Frappe.Businesses.Infrastructure;
using Frappe.Hosting.Defaults;
using Frappe.Identity.Contracts;
using Frappe.Media.Infrastructure;
using Frappe.Platform.Modules;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Testing;
using Frappe.Translations.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Frappe.Businesses.IntegrationTests.Support;

/// <summary>Whoever runs the platform, on the server, with a command of the Jobs host.</summary>
internal static class SupportSteps
{
    /// <summary>What Eva writes of a case. No owner ever reads it.</summary>
    public const string Reason = "Ana called on Monday";

    /// <summary>Runs one as Eva. Gives how the process ended and each line it showed.</summary>
    public static async Task<(int Exit, IReadOnlyList<string> Lines)> RunAsync(
        this BusinessesApp app,
        string command,
        params string[] options
    )
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(app.Settings);
        builder.AddFrappeDefaults(HostRole.Jobs);
        builder.AddModules([new BusinessesModule(), new TranslationsModule(), new MediaModule()]);
        builder.Services.AddSingleton<IIdentityFacade>(app.People);
        using var host = builder.Build();
        await using var output = new StringWriter(CultureInfo.InvariantCulture);
        var exit = await OperatorCommands.RunAsync(
            host,
            [command, .. options, "--by", "Eva", "--reason", Reason],
            CancellationToken.None,
            output
        );
        return (exit, output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>One that has to go well, in a business.</summary>
    public static async Task<IReadOnlyList<string>> SupportAsync(
        this BusinessesApp app,
        Guid business,
        string command,
        params string[] options
    )
    {
        var (exit, lines) = await app.RunAsync(command, ["--tenant", business.ToString("D"), .. options]);
        return exit == 0 ? lines : throw new InvalidOperationException($"'{command}' ended with {exit}.");
    }

    public static async Task<JsonElement> ShowAsync(this BusinessesApp app, Guid business)
    {
        var lines = await app.SupportAsync(business, "show-business");
        return JsonSerializer.Deserialize<JsonElement>(lines.Single());
    }

    /// <summary>The platform empties what was erased, and Media deletes the files. Another test may have its turn.</summary>
    public static async Task EmptyAsync(this BusinessesApp app)
    {
        foreach (var job in new[] { "platform.empty_erased_tenants", "media.erase_files" })
        {
            var outcome = JobOutcome.Skipped;
            await FrappeApp.WaitUntilAsync(
                async () =>
                {
                    outcome = await app.Launcher.RunAsync(job, TimeProvider.System.GetUtcNow(), CancellationToken.None);
                    return outcome is not JobOutcome.Skipped;
                },
                $"{job} has its turn"
            );
            await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        }
    }
}
