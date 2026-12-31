using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.SettleBranches;

/// <summary>
/// Writes down the branches whose last day ended. They are closed for good since then, whoever asks: this tells other
/// modules, and leaves their name and their place to another. It tells too what the others need that their owners may
/// not know.
/// </summary>
/// <param name="AsOf">The tick that asked.</param>
[System]
internal sealed record SettleBranches(DateTimeOffset AsOf) : ICommand<Result>;
