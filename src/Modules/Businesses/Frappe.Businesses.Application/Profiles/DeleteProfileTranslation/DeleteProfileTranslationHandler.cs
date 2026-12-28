using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.DeleteProfileTranslation;

internal sealed class DeleteProfileTranslationHandler(
    IProfileRepository profiles,
    ProfileTranslator translator,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<DeleteProfileTranslation, Result>
{
    public async ValueTask<Result> Handle(DeleteProfileTranslation command, CancellationToken cancellationToken)
    {
        if (await profiles.HoldAsync(caller.Business(), cancellationToken) is not { } profile)
            return BusinessErrors.NotFound;

        var before = ProfileTexts.Of(profile);
        var changed = profile.DeleteTranslation(command.Text, command.Language, time.GetUtcNow());
        if (changed.IsSuccess)
            await translator.AskAsync(profile, before, cancellationToken);

        return changed;
    }
}
