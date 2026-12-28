using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.GetPhoto;

internal sealed class GetPhotoHandler(IGetPhotoQueryService photos, IAuditNote audit)
    : IQueryHandler<GetPhoto, Result<PhotoResponse>>
{
    public async ValueTask<Result<PhotoResponse>> Handle(GetPhoto query, CancellationToken cancellationToken)
    {
        if (await photos.GetAsync(query.WidgetId, cancellationToken) is not { } photo)
            return WidgetErrors.PhotoNotFound(query.WidgetId);

        audit.About<Widget>(query.WidgetId.Value.ToString("D"));
        return photo;
    }
}
