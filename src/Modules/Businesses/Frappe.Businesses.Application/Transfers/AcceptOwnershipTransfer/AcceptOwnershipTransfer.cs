using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.AcceptOwnershipTransfer;

/// <summary>Whoever the business is offered to becomes its primary owner, so they are asked who they are again.</summary>
[Permission(BusinessPermissions.AnswerTransfer), StepUp]
internal sealed record AcceptOwnershipTransfer : ICommand<Result>;
