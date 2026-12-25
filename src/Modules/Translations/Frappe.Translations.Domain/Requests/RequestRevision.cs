using Frappe.Platform.Domain;

namespace Frappe.Translations.Domain.Requests;

/// <summary>Which change of a text it is: a number of whoever has it, that only grows.</summary>
internal readonly record struct RequestRevision(long Value) : IValueObject<long>
{
    public bool IsAfter(RequestRevision other) => Value > other.Value;
}
