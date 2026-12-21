using Frappe.Geo.Application.Catalogue;
using Frappe.Geo.Domain.Languages;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Languages.ListLanguages;

internal sealed class ListLanguagesHandler(IListLanguagesQueryService languages, ICurrentLocale current)
    : IQueryHandler<ListLanguages, Result<OffsetPage<LanguageSummary>>>
{
    public async ValueTask<Result<OffsetPage<LanguageSummary>>> Handle(
        ListLanguages query,
        CancellationToken cancellationToken
    )
    {
        var stored = await languages.ListAsync(cancellationToken);
        return NamedPage.Of(
            stored.Select(one => new LanguageSummary(
                one.Tag,
                one.Name.For(current.Locale),
                one.OwnName,
                one.Direction == TextDirection.RightToLeft ? WritingDirection.Rtl : WritingDirection.Ltr
            )),
            one => one.Name,
            one => one.Tag,
            query.Page
        );
    }
}
