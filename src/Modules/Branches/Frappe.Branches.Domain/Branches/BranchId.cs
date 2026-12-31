using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches;

internal readonly record struct BranchId(Guid Value) : IValueObject<Guid>, IParsable<BranchId>
{
    public static BranchId New() => new(Guid.CreateVersion7());

    public static BranchId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out BranchId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new BranchId(value);
        return parsed;
    }
}
