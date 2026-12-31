using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Options.ListBranchOptions;

/// <summary>Everything there is to choose from when a branch is set up. It is the same for everybody.</summary>
[Public]
internal sealed record ListBranchOptions : IQuery<Result<BranchOptionsResponse>>;
