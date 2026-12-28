using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>Which choice of a logo it is, also the one of having none: each is one more.</summary>
internal readonly record struct LogoRevision(long Value) : IValueObject<long>
{
    public LogoRevision Next() => new(Value + 1);
}
