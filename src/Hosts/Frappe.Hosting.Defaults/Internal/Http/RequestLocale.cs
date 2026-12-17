using Frappe.Platform.Domain;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>The language of one request. It starts as what the caller asked for and settles once the tenant is known.</summary>
internal sealed class RequestLocale(Locale? negotiated, Locale fallback)
{
    /// <summary>The supported locale the caller asked for, when there is one.</summary>
    public Locale? Negotiated => negotiated;

    /// <summary>The locale the response is written in.</summary>
    public Locale Current { get; private set; } = negotiated ?? fallback;

    public void Settle(Locale locale) => Current = locale;
}
