using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Frappe.Hosting.Defaults.Internal.Tenancy;

/// <summary>
/// Fails the start of a host that fans work out to every tenant when nothing can list them: its per-tenant jobs
/// would run for nobody, and nothing would say so.
/// </summary>
internal sealed class TenantDirectoryCheck(IServiceProviderIsService services) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (services.IsService(typeof(ITenantDirectory)))
            return Task.CompletedTask;

        throw new InvalidOperationException(
            $"No {nameof(ITenantDirectory)} is registered. The module that owns tenants registers its own; the "
                + "in-memory one exists only in the Development environment."
        );
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
