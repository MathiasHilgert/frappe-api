using Frappe.Identity.Application.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

/// <summary>Counts a try, and says which code of the change is being tried.</summary>
[System]
internal sealed record CountEmailChangeTry(SubjectId SubjectId, EmailChangeId EmailChangeId)
    : ICommand<Result<CountedTry>>;
