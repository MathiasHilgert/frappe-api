using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.RegisterInvited;

[System]
internal sealed record CreateInvitedAccount(AddressLinkId Link, Registrant Registrant, PasswordHash PasswordHash)
    : ICommand<Result<SessionHolder>>;
