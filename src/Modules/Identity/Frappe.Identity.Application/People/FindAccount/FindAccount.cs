using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.People.FindAccount;

/// <summary>Another module asks whether an address has an account.</summary>
[System]
internal sealed record FindAccount(Email Email) : IQuery<Result<bool>>;
