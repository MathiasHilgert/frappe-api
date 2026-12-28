using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Housekeeping.SettleBusiness;

/// <summary>Something of the business that gets it is due.</summary>
/// <param name="AsOf">The moment it was looked at.</param>
[InternalMessage("business.due")]
internal sealed record BusinessIsDue(DateTimeOffset AsOf) : IInternalMessage;
