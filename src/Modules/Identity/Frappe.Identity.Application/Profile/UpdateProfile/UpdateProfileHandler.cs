using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Profile.UpdateProfile;

internal sealed class UpdateProfileHandler(ISubjectRepository subjects, ICurrentPrincipal caller)
    : ICommandHandler<UpdateProfile, Result>
{
    public async ValueTask<Result> Handle(UpdateProfile command, CancellationToken cancellationToken)
    {
        if (await subjects.GetAsync(caller.Subject(), cancellationToken) is not { Account: { } account })
            return AccountErrors.NotFound;

        account.Describe(command.GivenName, command.FamilyName, command.Locale);
        return Result.Success;
    }
}
