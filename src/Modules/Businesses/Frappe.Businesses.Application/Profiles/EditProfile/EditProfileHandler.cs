using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Application.Logos;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Types;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.EditProfile;

internal sealed class EditProfileHandler(
    IProfileRepository profiles,
    BusinessTypeCatalogue catalogue,
    ProfileTranslator translator,
    LogoKeeper logos,
    IKnownLanguages languages,
    ICurrentPrincipal caller,
    ICache cache,
    CacheKeys keys,
    TimeProvider time
) : ICommandHandler<EditProfile, Result>
{
    public async ValueTask<Result> Handle(EditProfile command, CancellationToken cancellationToken)
    {
        var changes = command.Changes;
        if (await profiles.HoldAsync(caller.Business(), cancellationToken) is not { } profile)
            return BusinessErrors.NotFound;

        var unknownTypes = await UnknownTypesAsync(profile, changes, cancellationToken);
        var isSpoken = changes.Language is not { } chosen || languages.Has(chosen);
        if (ProfileErrors.Together(unknownTypes, isSpoken ? null : ProfileErrors.UnknownLanguage) is { } wrong)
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
            await cache.InvalidateAsync(keys.For(BusinessLanguage.Name), cancellationToken);

        return Result.Success;
    }

    /// <summary>
    /// Only what is chosen now has to be on offer: a type that nobody can choose any more stays with whoever had it.
    /// </summary>
    private async ValueTask<Error?> UnknownTypesAsync(
        Profile profile,
        ProfileChanges changes,
        CancellationToken cancellationToken
    )
    {
        if (changes.MainType is null && changes.OtherTypes is null)
            return null;

        var offered = await catalogue.OfferedAsync(cancellationToken);
        var codes = offered.Select(type => type.Code).ToHashSet(StringComparer.Ordinal);
        return ProfileErrors.UnknownTypes(changes.MainType ?? profile.MainType, changes.OtherTypes ?? [], type =>
            type == profile.MainType || profile.OtherTypes.Contains(type) || codes.Contains(type.Value)
        );
    }
}
