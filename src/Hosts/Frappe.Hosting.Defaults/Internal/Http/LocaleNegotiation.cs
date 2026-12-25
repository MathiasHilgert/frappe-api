using Frappe.Platform.Domain;
using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>Chooses the language of a request among the supported ones, by RFC 4647 lookup on Accept-Language.</summary>
internal static class LocaleNegotiation
{
    public static Task RunAsync(HttpContext context, RequestDelegate next)
    {
        var options = context.RequestServices.GetRequiredService<IOptions<LocalizationOptions>>().Value;
        var accepted = context.Request.GetTypedHeaders().AcceptLanguage;
        var locale = new RequestLocale(
            Choose(accepted, options.Supported.Prepend(options.Default)),
            Choose(accepted, options.Content),
            Locale.Create(options.Default).Value
        );
        context.Features.Set(locale);
        context.Response.OnStarting(() =>
        {
            // The language the caller is answered in, unless the endpoint said which one its content is in.
            if (context.Response.Headers.ContentLanguage.Count == 0)
                context.Response.Headers.ContentLanguage = locale.Current.Value;

            context.Response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptLanguage);
            return Task.CompletedTask;
        });
        return next(context);
    }

    internal static Locale? Choose(IList<StringWithQualityHeaderValue> accepted, IEnumerable<string> tags)
    {
        if (accepted.Count == 0)
            return null;

        Locale[] supported = [.. tags.Select(tag => Locale.Create(tag).Value).Distinct()];
        foreach (
            var range in accepted.Where(range => range.Quality is not 0).OrderByDescending(range => range.Quality ?? 1)
        )
        {
            // "*" and anything after it accept any language, which is the same as not choosing one.
            if (!Locale.TryCreate(range.Value.Value, out var wanted))
                return null;

            if (Match(wanted, supported) is { } match)
                return match;
        }

        return null;
    }

    private static Locale? Match(Locale wanted, Locale[] supported)
    {
        for (var candidate = wanted; candidate is not null; candidate = candidate.Parent)
        {
            if (supported.Contains(candidate))
                return candidate;
        }

        // A caller that asks for a language alone gets the regional variant the platform does have.
        return Array.Find(supported, locale => locale.Value.StartsWith(wanted.Value + "-", StringComparison.Ordinal));
    }
}
