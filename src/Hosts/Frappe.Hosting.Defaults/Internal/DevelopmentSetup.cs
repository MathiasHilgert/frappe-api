using Frappe.Hosting.Defaults.Internal.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>What a development machine may do without.</summary>
internal static class DevelopmentSetup
{
    public static void AddFrappeDevelopment(this IHostApplicationBuilder builder)
    {
        builder
            .Services.AddOptions<DevelopmentOptions>()
            .Bind(builder.Configuration.GetSection(DevelopmentOptions.Section))
            .ValidateOnStart();
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<DevelopmentOptions>, DevelopmentOptionsValidator>()
        );
    }
}
