using Frappe.Sample.Application;
using Frappe.Sample.Application.Abstractions;
using Frappe.Sample.Domain.Orders;
using Frappe.Sample.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Frappe.Sample.Infrastructure;

/// <summary>The sample module's services, added to any host (S2).</summary>
public static class SampleModule
{
    /// <summary>Adds the sample module's services to <paramref name="builder"/>.</summary>
    public static IHostApplicationBuilder AddSample(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddSingleton<Greeter>();
        builder.Services.AddSingleton<InMemoryOrders>();
        builder.Services.AddSingleton<IOrderRepository>(services => services.GetRequiredService<InMemoryOrders>());
        builder.Services.AddSingleton<IOrderQueries>(services => services.GetRequiredService<InMemoryOrders>());
        builder.Services.AddSampleHandlers();
        return builder;
    }
}
