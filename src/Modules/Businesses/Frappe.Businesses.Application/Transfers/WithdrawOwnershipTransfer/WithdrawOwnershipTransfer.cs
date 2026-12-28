using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.WithdrawOwnershipTransfer;

/// <summary>The primary owner takes the offer back. Nobody is told.</summary>
[Permission(BusinessPermissions.OfferTransfer)]
internal sealed record WithdrawOwnershipTransfer : ICommand<Result>;
