using Frappe.Platform.Domain;
using Frappe.Platform.Triggers;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>The language of one request. It starts as what the caller asked for and settles once the tenant is known.</summary>
internal sealed class RequestLocale(Locale? negotiated, Locale? reader, Locale fallback)
{
    /// <summary>The supported locale the caller asked for, when there is one.</summary>
    public Locale? Negotiated => negotiated;

    /// <summary>The locale the caller reads what a business writes in: one they asked for, or the one of the tenant.</summary>
    public Locale? Reader { get; private set; } = reader;

    /// <summary>What the caller did not ask for.</summary>
    public LocaleDefaults TakenByDefault { get; } =
        (negotiated is null ? LocaleDefaults.System : LocaleDefaults.None)
        | (reader is null ? LocaleDefaults.Reader : LocaleDefaults.None);

    /// <summary>The locale the response is written in.</summary>
    public Locale Current { get; private set; } = negotiated ?? fallback;

    /// <summary>What a caller who named no language gets. One the system does not speak was still asked for.</summary>
    public void Settle(SettledLocales locales)
    {
        Current = locales.System;
        Reader ??= locales.Reader;
    }
}
