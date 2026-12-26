using Frappe.Platform.Domain;

namespace Frappe.Translations.Domain.Requests;

/// <summary>A language a request still waits for. It goes when it is told.</summary>
internal sealed class RequestedLanguage
{
    internal RequestedLanguage(Locale language) => Language = language;

    public Locale Language { get; private set; }

    /// <summary>
    /// Until when somebody is translating it: another worker does not pay for the same meanwhile. One that died leaves it
    /// to the next when the time ends.
    /// </summary>
    public DateTimeOffset? TakenUntil { get; private set; }

    internal void Take(DateTimeOffset until) => TakenUntil = until;

    internal void Release() => TakenUntil = null;
}
