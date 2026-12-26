using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Profile.UpdateProfile;

internal sealed class UpdateProfileHandler(
    ISubjectRepository subjects,
    ICurrentPrincipal caller,
    IKnownLanguages languages,
    TimeProvider time
) : ICommandHandler<UpdateProfile, Result>
{
    public async ValueTask<Result> Handle(UpdateProfile command, CancellationToken cancellationToken)
    {
        if (command.Locale is { } chosen && !languages.Has(chosen))
            return AccountErrors.UnknownLanguage;

        if (await subjects.GetAsync(caller.Subject(), cancellationToken) is not { Account: not null } subject)
            return AccountErrors.NotFound;

        subject.Describe(command.GivenName, command.FamilyName, command.Locale, time.GetUtcNow());
        return Result.Success;
    }
}
