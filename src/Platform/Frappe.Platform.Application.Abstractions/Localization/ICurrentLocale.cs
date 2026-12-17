using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Localization;

/// <summary>
/// The language of whoever caused the current work: what the caller asked for, then the tenant's default, then the
/// platform's. A message carries it, so work done later still speaks the language of the request that asked for it.
/// </summary>
public interface ICurrentLocale
{
    Locale Locale { get; }
}
