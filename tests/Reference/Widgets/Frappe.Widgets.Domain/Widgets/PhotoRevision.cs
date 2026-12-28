using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Widgets;

/// <summary>Which choice of a photo it is: each one is one more.</summary>
internal readonly record struct PhotoRevision(long Value) : IValueObject<long>
{
    public PhotoRevision Next() => new(Value + 1);
}
