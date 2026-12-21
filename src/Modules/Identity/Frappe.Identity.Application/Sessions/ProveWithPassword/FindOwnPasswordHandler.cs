using Frappe.Identity.Application.Ports;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.ProveWithPassword;

internal sealed class FindOwnPasswordHandler(ISubjectRepository subjects)
    : ICommandHandler<FindOwnPassword, Result<OwnPassword?>>
{
    public async ValueTask<Result<OwnPassword?>> Handle(FindOwnPassword command, CancellationToken cancellationToken)
    {
        var subject = await subjects.GetAsync(command.SubjectId, cancellationToken);
        return Result.Of(
            subject is { Password: { } password, Account.Email: { } email }
                ? new OwnPassword(email, password.Hash, password.ChangedAt)
                : null
        );
    }
}
