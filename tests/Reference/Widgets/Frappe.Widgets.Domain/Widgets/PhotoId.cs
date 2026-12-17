using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Widgets;

internal readonly record struct PhotoId(Guid Value) : IValueObject<Guid>, IParsable<PhotoId>
{
    public static PhotoId New() => new(Guid.CreateVersion7());

    public static PhotoId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out PhotoId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new PhotoId(value);
        return parsed;
    }
}
