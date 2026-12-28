using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Media.Domain.Galleries;

/// <summary>The id of the business whose pictures they are.</summary>
internal readonly record struct GalleryId(Guid Value) : IValueObject<Guid>, IParsable<GalleryId>
{
    public static GalleryId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out GalleryId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new GalleryId(value);
        return parsed;
    }
}
