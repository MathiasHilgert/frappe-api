using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Inspections;

/// <summary>One run of something, which may have left several entries.</summary>
internal readonly record struct OperationId(Guid Value) : IValueObject<Guid>;
