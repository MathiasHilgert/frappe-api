using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Application.Logos;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.EditProfile;

internal sealed class EditProfileHandler(
    IProfileRepository profiles,
    ProfileChoices choices,
    BusinessLanguage languages,
    ProfileTranslator translator,
    LogoKeeper logos,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<EditProfile, Result>
{
    public async ValueTask<Result> Handle(EditProfile command, CancellationToken cancellationToken)
    {
        var changes = command.Changes;
        if (await profiles.HoldAsync(caller.Business(), cancellationToken) is not { } profile)
            return BusinessErrors.NotFound;

        if (await choices.RefusalOfAsync(changes, profile, cancellationToken) is { } wrong)
            return wrong;

        var (language, texts, logo) = (profile.Language, ProfileTexts.Of(profile), ChosenLogo.Of(profile));
        var edited = profile.Edit(changes, time.GetUtcNow());
        if (edited.IsFailure)
            return edited;

        profiles.KeepCard(profile);
        logos.Tell(profile, logo);
        if (logo.IsSeen && profile.Logo is null)
            await profiles.KeepMailLogoAsync(profile.Id, png: null, cancellationToken);

        await translator.AskAsync(profile, texts, cancellationToken);
        if (profile.Language != language)
            await languages.ForgetAsync(cancellationToken);

        return Result.Success;
    }
}
