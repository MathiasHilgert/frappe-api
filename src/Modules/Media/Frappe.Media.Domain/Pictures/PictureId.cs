using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Media.Domain.Pictures;

internal readonly record struct PictureId(Guid Value) : IValueObject<Guid>, IParsable<PictureId>
{
    public static PictureId New() => new(Guid.CreateVersion7());

    public static PictureId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out PictureId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new PictureId(value);
        return parsed;
    }
}
