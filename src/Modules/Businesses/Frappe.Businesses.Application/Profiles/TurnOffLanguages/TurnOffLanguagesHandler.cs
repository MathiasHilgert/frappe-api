using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.TurnOffLanguages;

internal sealed class TurnOffLanguagesHandler(
    IProfileRepository profiles,
    ProfileTranslator translator,
    IKnownLanguages languages,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<TurnOffLanguages, Result>
{
    public async ValueTask<Result> Handle(TurnOffLanguages command, CancellationToken cancellationToken)
    {
        if (ProfileErrors.UnknownLanguages(command.TurnedOff, languages.Has) is { } unknown)
            return unknown;

        if (await profiles.HoldAsync(caller.Business(), cancellationToken) is not { } profile)
            return BusinessErrors.NotFound;

        var before = ProfileTexts.Of(profile);
        var changed = profile.TurnOff(command.Text, command.TurnedOff, time.GetUtcNow());
        if (changed.IsSuccess)
            await translator.AskAsync(profile, before, cancellationToken);

        return changed;
    }
}
