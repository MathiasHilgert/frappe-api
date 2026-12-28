using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Media.IntegrationTests.Store;

/// <summary>The module with its store out of reach: what requires it is refused before it runs.</summary>
public sealed class StoreDownApp : MediaApp
{
    protected override void ConfigureApi(IServiceCollection services)
    {
        base.ConfigureApi(services);
        services.Replace(ServiceDescriptor.Singleton<IDependencyHealth, StoreDown>());
    }
}
