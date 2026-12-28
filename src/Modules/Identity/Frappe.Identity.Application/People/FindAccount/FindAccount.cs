using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.People.FindAccount;

/// <summary>Another module asks whether an address has an account, and what language it reads.</summary>
[System]
internal sealed record FindAccount(Email Email) : IQuery<Result<KnownAddress>>;
