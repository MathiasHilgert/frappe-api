using System.Text.RegularExpressions;
using Frappe.Platform.Application.Abstractions.Webhooks;
using Frappe.Platform.Http;
using Frappe.Platform.Modules;
using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>
/// Maps <c>/webhooks/&lt;provider&gt;</c> for every webhook endpoint a module declares, outside the tenant
/// routes. A delivery is verified, stored encrypted in the module's webhook inbox and answered at once; an
/// unverifiable one is answered 401 and never stored.
/// </summary>
internal static partial class WebhookEndpoints
{
    private const string Suffix = "WebhookEndpoint";

    public static void MapWebhookEndpoints(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var verified = Once(
            nameof(IWebhookVerifier),
            services.GetServices<IWebhookVerifier>().Select(port => port.Provider)
        );
        var translated = Once(
            nameof(IWebhookTranslator),
            services.GetServices<IWebhookTranslator>().Select(port => port.Provider)
        );
        HashSet<string> mapped = new(StringComparer.Ordinal);

        foreach (var module in app.Services.GetServices<ModuleDescriptor>())
        {
            var endpoints = module
                .Assemblies.SelectMany(assembly => assembly.GetTypes())
                .Where(type =>
                    type is { IsClass: true, IsAbstract: false } && typeof(IWebhookEndpoint).IsAssignableFrom(type)
                )
                .OrderBy(type => type.FullName, StringComparer.Ordinal);

            foreach (var type in endpoints)
            {
                var provider = ((IWebhookEndpoint)Activator.CreateInstance(type, nonPublic: true)!).Provider;
                Check(type, provider, verified, translated, mapped);
                var source = new WebhookNotificationSource(module.Name, provider);
                Func<HttpContext, Task<IResult>> receive = http => ReceiveAsync(http, source);
                app.MapPost(WebhookRoutes.Path(provider), receive)
                    .WithMetadata(new WebhookMetadata(module.Name, provider))
                    .WithTags(module.Name)
                    .ExcludeFromDescription();
            }
        }
    }

    /// <summary>A webhook that could never be received fails the start, not the provider's first delivery.</summary>
    internal static void Check(
        Type type,
        string provider,
        HashSet<string> verified,
        HashSet<string> translated,
        HashSet<string> mapped
    )
    {
        if (!ProviderName().IsMatch(provider))
        {
            throw new InvalidOperationException(
                $"{type.Name} names the provider '{provider}'; a provider is lowercase kebab-case, such as 'mercado-pago'."
            );
        }

        var expected = provider.Replace("-", string.Empty, StringComparison.Ordinal) + Suffix;
        if (!string.Equals(type.Name, expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"{type.Name} receives '{provider}' webhooks, so it must be named <Provider>{Suffix}."
            );
        }

        if (!verified.Contains(provider))
        {
            throw new InvalidOperationException(
                $"{type.Name} receives '{provider}' webhooks, but no {nameof(IWebhookVerifier)} for that provider is registered."
            );
        }

        if (!translated.Contains(provider))
        {
            throw new InvalidOperationException(
                $"{type.Name} receives '{provider}' webhooks, but no {nameof(IWebhookTranslator)} for that provider is registered."
            );
        }

        if (!mapped.Add(provider))
            throw new InvalidOperationException($"More than one endpoint receives '{provider}' webhooks.");
    }

    /// <summary>The providers a port is implemented for, each exactly once.</summary>
    internal static HashSet<string> Once(string port, IEnumerable<string> providers)
    {
        HashSet<string> known = new(StringComparer.Ordinal);
        foreach (var provider in providers)
        {
            if (!known.Add(provider))
                throw new InvalidOperationException($"More than one {port} is registered for '{provider}'.");
        }

        return known;
    }

    private static async Task<IResult> ReceiveAsync(HttpContext http, WebhookNotificationSource source)
    {
        var cancellationToken = http.RequestAborted;
        using var buffer = new MemoryStream();
        await http.Request.Body.CopyToAsync(buffer, cancellationToken);
        var body = buffer.ToArray();

        Dictionary<string, string> headers = new(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in http.Request.Headers)
            headers[name] = value.ToString();

        var verifier = http
            .RequestServices.GetServices<IWebhookVerifier>()
            .Single(candidate => string.Equals(candidate.Provider, source.Provider, StringComparison.Ordinal));
        var verification = await verifier.VerifyAsync(new WebhookDelivery(headers, body), cancellationToken);
        var logger = http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(WebhookEndpoints));
        if (verification.NotificationId is not { } notificationId)
        {
            Log.Rejected(logger, source.Provider);
            return Problems.Of(StatusCodes.Status401Unauthorized);
        }

        var stored = await http
            .RequestServices.GetRequiredService<IWebhookInbox>()
            .StoreAsync(
                new WebhookNotification(source.Module, source.Provider, notificationId),
                body,
                cancellationToken
            );
        if (!stored)
            Log.Duplicate(logger, source.Provider, notificationId);

        // The provider is answered at once, the same for a first delivery and for a repeated one: the work
        // happens later, once.
        return TypedResults.Ok();
    }

    [GeneratedRegex(
        @"^[a-z][a-z0-9]*(-[a-z0-9]+)*\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex ProviderName();

    private sealed record WebhookNotificationSource(string Module, string Provider);

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 1,
            Level = LogLevel.Warning,
            Message = "A webhook of {Provider} could not be verified and was not stored"
        )]
        public static partial void Rejected(ILogger logger, string provider);

        [LoggerMessage(
            EventId = 2,
            Level = LogLevel.Information,
            Message = "The webhook {NotificationId} of {Provider} was already stored"
        )]
        public static partial void Duplicate(ILogger logger, string provider, string notificationId);
    }
}
