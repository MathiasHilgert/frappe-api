using Frappe.Platform.Domain;
using Frappe.Translations.Application.Texts;

namespace Frappe.Translations.Application.Ports;

/// <summary>Who translates. Every call is paid by the letter, so it is asked once and never inside a transaction.</summary>
internal interface ITranslationProvider
{
    /// <summary>Which one it is. What one translated is not taken for what another would.</summary>
    string Name { get; }

    /// <summary>The languages it translates to.</summary>
    IReadOnlyList<Locale> Languages { get; }

    /// <summary>Translates texts that share a context. It answers why when it cannot, and never throws for it.</summary>
    Task<ProviderAnswer> TranslateAsync(ProviderRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// The share of what the account may translate that is used, from 0 to 1; none when it has no limit, or when it does not
    /// answer.
    /// </summary>
    Task<double?> UsedAsync(CancellationToken cancellationToken);
}
