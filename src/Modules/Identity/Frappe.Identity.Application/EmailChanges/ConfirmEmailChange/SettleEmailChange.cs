using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

/// <summary>Keeps that the change was made, and the address the account had.</summary>
[System]
internal sealed record SettleEmailChange(EmailChangeId EmailChangeId, Email Previous) : ICommand<Result>;
