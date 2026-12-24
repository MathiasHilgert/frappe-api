using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Entries;

/// <summary>An entry of the audit. The platform writes them: this module reads them and makes none.</summary>
internal readonly record struct EntryId(Guid Value) : IValueObject<Guid>, IParsable<EntryId>
{
    public static EntryId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out EntryId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new EntryId(value);
        return parsed;
    }
}
