using Frappe.Hosting.Defaults;
using Frappe.Identity.Infrastructure;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Frappe.Identity.IntegrationTests.Recoveries;

/// <summary>What whoever runs the platform does, with a command.</summary>
internal static class RecoverySteps
{
    public static async Task GiveBackAsync(this IdentityApp app, string email)
    {
        var exit = await app.RunCommandAsync(
            "give-account-back",
            "--email",
            email,
            "--reason",
            "Called",
            "--by",
            "Eva"
        );
        if (exit != 0)
            throw new InvalidOperationException($"The account was not given back: the command ended with {exit}.");
    }

    public static async Task<int> RunCommandAsync(this IdentityApp app, params string[] args)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(app.Settings);
        builder.AddFrappeDefaults(HostRole.Jobs);
        builder.AddModules([new IdentityModule()]);
        using var host = builder.Build();
        return OperatorCommands.IsRequested(args)
            ? await OperatorCommands.RunAsync(host, args, CancellationToken.None)
            : throw new InvalidOperationException("The arguments name no command.");
    }
}
