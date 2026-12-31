using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Support.RaiseBranchLimit;

/// <summary>A business has more branches than anybody may, and support lets it.</summary>
[System]
internal sealed record RaiseBranchLimit(RaisedMaximum Maximum) : ICommand<Result>;
