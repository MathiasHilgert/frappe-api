using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.OfferOwnershipTransfer;

/// <summary>The primary owner offers the business to another owner, so they are asked who they are again.</summary>
[Permission(BusinessPermissions.OfferTransfer), StepUp]
internal sealed record OfferOwnershipTransfer(PersonId PersonId) : ICommand<Result<OwnershipTransferResponse>>;
