using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.SetAddress;

/// <summary>Says where a branch in preparation is. Whether others see it does not change.</summary>
[Permission(BranchPermissions.Edit)]
[VersionOf<Branch>]
internal sealed record SetAddress(BranchId BranchId, Address Address, LocalityCode Locality, bool ConfirmsDistance)
    : ICommand<Result>;
