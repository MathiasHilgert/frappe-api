using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

/// <summary>Whoever asked for the change gives the code of the mail: the new address is theirs, and counts.</summary>
[Self]
internal sealed record ConfirmEmailChange(EmailChangeId EmailChangeId, OneTimeCode Code) : ICommand<Result>;
