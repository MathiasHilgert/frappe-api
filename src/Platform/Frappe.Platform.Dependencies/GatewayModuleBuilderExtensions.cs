using System.Text.RegularExpressions;
using Frappe.Platform.Dependencies.Internal;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Dependencies;

public static partial class GatewayModuleBuilderExtensions
{
    /// <summary>
    /// Registers the adapter of a gateway port with everything a call to a provider needs: options validated at
    /// startup, an <see cref="HttpClient"/> with the host's resilience, a health check and a criticality.
    /// </summary>
    public static IModuleBuilder AddGateway<TPort, TAdapter, TOptions>(
        this IModuleBuilder module,
        string section,
        Criticality criticality
    )
        where TPort : class
        where TAdapter : class, TPort
        where TOptions : GatewayOptions
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentException.ThrowIfNullOrWhiteSpace(section);

        var validator = module
            .Assemblies.SelectMany(assembly => assembly.GetTypes())
            .SingleOrDefault(type => type.IsClass && typeof(IValidateOptions<TOptions>).IsAssignableFrom(type))
            ?? throw new InvalidOperationException($"{typeof(TOptions).Name} has no validator in its module.");
        module.Services.AddSingleton(typeof(IValidateOptions<TOptions>), validator);
        module.Services.AddOptions<TOptions>().Bind(module.Configuration.GetSection(section)).ValidateOnStart();

        module.Services.AddHttpClient<TPort, TAdapter>(typeof(TPort).Name, (services, client) =>
            client.BaseAddress = services.GetRequiredService<IOptions<TOptions>>().Value.BaseAddress
        );
        module.Services.AddDependency<GatewayHealthCheck<TPort, TOptions>>(
            NameOf(typeof(TPort)),
            criticality,
            typeof(TPort)
        );
        return module;
    }

    /// <summary><c>IPaymentGateway</c> is shown as <c>payment-gateway</c>.</summary>
    internal static string NameOf(Type port) =>
        string.Concat(WordStart().Replace(port.Name[1..], "-$0").Select(char.ToLowerInvariant));

    [GeneratedRegex("(?<!^)[A-Z]", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WordStart();
}
