using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Rosters;

/// <summary>The id of the business, which has one roster.</summary>
internal readonly record struct RosterId(Guid Value) : IValueObject<Guid>;
