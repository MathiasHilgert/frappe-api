using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>The module with its blob store out of reach: what requires it is refused before it runs.</summary>
public sealed class BlobsDownApp : WidgetsApp
{
    protected override void ConfigureApi(IServiceCollection services)
    {
        base.ConfigureApi(services);
        services.Replace(ServiceDescriptor.Singleton<IDependencyHealth, BlobsDown>());
    }
}
