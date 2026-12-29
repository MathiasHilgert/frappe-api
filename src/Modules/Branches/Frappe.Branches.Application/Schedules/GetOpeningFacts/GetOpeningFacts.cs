using Frappe.Branches.Contracts;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.GetOpeningFacts;

/// <summary>Another module asks whether a way of serving of a branch is open at an instant.</summary>
[System]
internal sealed record GetOpeningFacts(BranchId BranchId, Service Service, DateTimeOffset At)
    : IQuery<Result<OpeningFacts>>;
