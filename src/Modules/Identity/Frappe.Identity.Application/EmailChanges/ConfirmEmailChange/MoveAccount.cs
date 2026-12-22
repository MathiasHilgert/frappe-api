using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

/// <summary>Gives the account another address, and says which one it had and when.</summary>
/// <param name="SubjectId">Whose account it is.</param>
/// <param name="SessionId">The session that asks for it. It may have ended since the request began.</param>
/// <param name="Email">The address from now on.</param>
[System]
internal sealed record MoveAccount(SubjectId SubjectId, SessionId SessionId, Email Email)
    : ICommand<Result<MovedAccount>>;
