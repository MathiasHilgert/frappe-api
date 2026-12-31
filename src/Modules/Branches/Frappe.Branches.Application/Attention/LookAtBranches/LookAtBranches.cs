using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Attention.LookAtBranches;

/// <summary>
/// Tells what the branches of a business need now, without waiting for the job that looks at them every hour.
/// </summary>
[System]
internal sealed record LookAtBranches : ICommand<Result>;
