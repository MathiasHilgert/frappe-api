using Frappe.Identity.Domain.EmailChanges;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.SendEmailChangeCode;

/// <summary>The mail did not arrive, or its code is no longer good.</summary>
[Self]
internal sealed record SendEmailChangeCode(EmailChangeId EmailChangeId) : ICommand<Result<EmailChangeResponse>>;
