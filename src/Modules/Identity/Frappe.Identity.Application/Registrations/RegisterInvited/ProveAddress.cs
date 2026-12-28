using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.RegisterInvited;

/// <summary>Finds the address of a link, when an account can be made with it.</summary>
[System]
internal sealed record ProveAddress(AddressToken Token, DocumentVersion Terms, DocumentVersion Privacy)
    : IQuery<Result<Email>>;
