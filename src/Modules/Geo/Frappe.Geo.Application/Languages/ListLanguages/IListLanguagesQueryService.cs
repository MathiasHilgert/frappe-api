namespace Frappe.Geo.Application.Languages.ListLanguages;

internal interface IListLanguagesQueryService
{
    /// <summary>Every language on offer. There are few by nature, so the page is cut by whoever asks.</summary>
    Task<IReadOnlyList<LanguageName>> ListAsync(CancellationToken cancellationToken);
}
