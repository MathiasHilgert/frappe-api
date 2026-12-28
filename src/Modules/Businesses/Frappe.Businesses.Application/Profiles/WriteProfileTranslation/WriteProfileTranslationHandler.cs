using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.WriteProfileTranslation;

internal sealed class WriteProfileTranslationHandler(
    IProfileRepository profiles,
    ProfileTranslator translator,
    IKnownLanguages languages,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<WriteProfileTranslation, Result>
{
    public async ValueTask<Result> Handle(WriteProfileTranslation command, CancellationToken cancellationToken)
    {
        if (!languages.IsRead(command.Language))
            return ProfileErrors.UnreadLanguage;

        if (await profiles.HoldAsync(caller.Business(), cancellationToken) is not { } profile)
            return BusinessErrors.NotFound;

        var before = ProfileTexts.Of(profile);
        var changed = profile.WriteTranslation(command.Text, command.Language, command.Translation, time.GetUtcNow());
        if (changed.IsSuccess)
            await translator.AskAsync(profile, before, cancellationToken);

        return changed;
    }
}
