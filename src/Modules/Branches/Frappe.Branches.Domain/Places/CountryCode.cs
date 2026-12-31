using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Places;

/// <summary>The country a branch is in, as Geo says it of its city. A branch never leaves it.</summary>
internal readonly record struct CountryCode(string Value) : IValueObject<string>
{
    public const int MaxLength = 2;
}
