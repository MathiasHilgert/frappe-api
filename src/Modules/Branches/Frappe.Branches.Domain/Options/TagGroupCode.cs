using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Options;

/// <summary>What some tags are about, such as <c>comforts</c>. It never changes.</summary>
internal readonly record struct TagGroupCode(string Value) : IValueObject<string>
{
    public const int MaxLength = 20;
}
