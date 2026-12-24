using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Erasures;

/// <summary>How many entries there were.</summary>
internal readonly record struct EntryCount(long Value) : IValueObject<long>;
