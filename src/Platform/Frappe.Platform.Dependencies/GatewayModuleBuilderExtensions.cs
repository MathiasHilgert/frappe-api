using System.Text.RegularExpressions;
using Frappe.Platform.Dependencies.Internal;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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

        // What a gateway logs of its calls is the platform's, not the default of the HTTP client: the default writes
        // the whole path, and a path may carry what nobody should find in a log.
        module.Services.TryAddSingleton<GatewayClientLogger>();
        module
            .Services.AddHttpClient<TPort, TAdapter>(typeof(TPort).Name, (services, client) =>
                client.BaseAddress = services.GetRequiredService<IOptions<TOptions>>().Value.BaseAddress
            )
            .RemoveAllLoggers()
            .AddLogger<GatewayClientLogger>();
        module.Services.AddDependency<GatewayHealthCheck<TPort, TOptions>>(
            NameOf(typeof(TPort)),
            criticality,
            typeof(TPort)
        );
        return module;
    }

    /// <summary><c>IPaymentGateway</c> is shown as <c>payment-gateway</c>.</summary>
    /// <summary>
    /// Says that a gateway is asked once per call: the retries every outside call gets by default are taken off
    /// it, and the breaker that stops calling a service that keeps failing stays. It is for a service whose calls
    /// are counted or paid, where a retry nobody counted is a cost, and for one that has a fallback of its own.
    /// </summary>
    /// <typeparam name="TPort">The port the gateway was added under.</typeparam>
    public static IModuleBuilder AskOnce<TPort>(this IModuleBuilder module)
        where TPort : class
    {
        ArgumentNullException.ThrowIfNull(module);
        module.Services.Configure<GatewayCalls>(calls => calls.AskedOnce.Add(typeof(TPort).Name));
        return module;
    }

    internal static string NameOf(Type port) =>
        string.Concat(WordStart().Replace(port.Name[1..], "-$0").Select(char.ToLowerInvariant));

    [GeneratedRegex("(?<!^)[A-Z]", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WordStart();
}
