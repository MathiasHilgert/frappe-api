namespace Frappe.Widgets.Domain.Widgets;

/// <summary>A photo that anybody can see, and where.</summary>
internal sealed record WidgetPhoto(PhotoId Id, Uri LargeUrl, Uri SmallUrl);
