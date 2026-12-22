using Frappe.Identity.Domain.Recoveries;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Recoveries.GiveAccountBack;

/// <summary>
/// Whoever runs the platform gives an account back to the person whose address was changed by somebody else.
/// </summary>
/// <param name="Previous">The address the person had, and reads.</param>
/// <param name="Reason">Why.</param>
/// <param name="Operator">Who does it.</param>
[System]
internal sealed record GiveAccountBack(Email Previous, OperatorNote Reason, OperatorNote Operator) : ICommand<Result>;
