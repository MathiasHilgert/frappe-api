using Frappe.Platform.Domain;

namespace Frappe.Media.Domain;

/// <summary>
/// A number that grows with each change of whoever says it, such as the version of an aggregate of another module. Messages
/// arrive in any order: with it, one that is older than the last is known.
/// </summary>
internal readonly record struct Revision(long Value) : IValueObject<long>
{
    public bool IsAfter(Revision other) => Value > other.Value;
}
