using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.RegisterInvited;

internal sealed class CreateInvitedAccountHandler(ISubjectRepository subjects, TimeProvider time)
    : ICommandHandler<CreateInvitedAccount, Result<SessionHolder>>
{
    public ValueTask<Result<SessionHolder>> Handle(CreateInvitedAccount command, CancellationToken cancellationToken)
    {
        // The database tells whether the address is still free: the link may be used twice at once.
        var subject = Subject.RegisterInvited(
            SubjectId.New(),
            command.Link,
            command.Registrant,
            command.PasswordHash,
            time.GetUtcNow()
        );
        subjects.Add(subject);
        return ValueTask.FromResult<Result<SessionHolder>>(SessionHolder.Of(subject));
    }
}
