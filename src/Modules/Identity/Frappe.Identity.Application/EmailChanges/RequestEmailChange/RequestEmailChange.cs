using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.RequestEmailChange;

/// <summary>Whoever is signed in wants another address. It counts once they give the code sent there.</summary>
[Self, StepUp]
internal sealed record RequestEmailChange(Email Email) : ICommand<Result<EmailChangeResponse>>;
