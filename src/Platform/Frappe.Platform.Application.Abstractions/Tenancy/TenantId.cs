using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Frappe.Platform.Application.Abstractions.Tenancy;

/// <summary>The id of a tenant. The platform knows nothing else about what a tenant is.</summary>
public readonly record struct TenantId(Guid Value) : IParsable<TenantId>
{
    public static TenantId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out TenantId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new TenantId(value);
        return parsed;
    }

    public override string ToString() => Value.ToString("D", CultureInfo.InvariantCulture);
}
