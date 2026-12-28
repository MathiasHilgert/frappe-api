using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.DeclineOwnershipTransfer;

/// <summary>Whoever the business is offered to does not want it.</summary>
[Permission(BusinessPermissions.AnswerTransfer)]
internal sealed record DeclineOwnershipTransfer : ICommand<Result>;
