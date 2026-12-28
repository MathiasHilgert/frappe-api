using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Housekeeping.SettleBusiness;

/// <summary>Ends what is over in the business of the work, and forgets what ended a while ago.</summary>
[System]
internal sealed record SettleBusiness : ICommand<Result>;
