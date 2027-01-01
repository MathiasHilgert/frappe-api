using Frappe.Businesses.Application.Types;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles;

/// <summary>
/// Whether what somebody chose for a profile is there to be chosen: its types and its language. Everything wrong is
/// told at once.
/// </summary>
internal sealed class ProfileChoices(BusinessTypeCatalogue catalogue, IKnownLanguages languages)
{
    /// <summary>For a new one, whose types all have to be on offer.</summary>
    /// <returns>How each type on offer is called, by its code.</returns>
    public async ValueTask<Result<IReadOnlyDictionary<string, string>>> ForNewAsync(
        TypesChosen types,
        Locale language,
        CancellationToken cancellationToken
    )
    {
        var offered = await catalogue.OfferedAsync(cancellationToken);
        var names = offered.ToDictionary(type => type.Code, type => type.Name, StringComparer.Ordinal);
        var unknown = ProfileErrors.UnknownTypes(types.Main, types.Others, type => names.ContainsKey(type.Value));
        return Together(unknown, language) is { } wrong ? wrong : names;
    }

    /// <summary>
    /// What is wrong with some changes; none when nothing is. Only what is chosen now has to be on offer: a type that
    /// nobody can choose any more stays with whoever had it.
    /// </summary>
    public async ValueTask<Error?> RefusalOfAsync(
        ProfileChanges changes,
        Profile profile,
        CancellationToken cancellationToken
    ) => Together(await UnknownTypesAsync(changes, profile, cancellationToken), changes.Language);

    private async ValueTask<Error?> UnknownTypesAsync(
        ProfileChanges changes,
        Profile profile,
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

    private Error? Together(Error? unknownTypes, Locale? language) =>
        ProfileErrors.Together(
            unknownTypes,
            language is null || languages.Has(language) ? null : ProfileErrors.UnknownLanguage
        );
}
