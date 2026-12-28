using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Application.Types;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Creations;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.CreateBusiness;

/// <summary>
/// The row of the person is held first, so their clicks take turns: the second one finds what the first one made, and
/// two businesses never take the last place.
/// </summary>
internal sealed class CreateBusinessHandler(
    ICreationRepository creations,
    IBusinessRepository businesses,
    IProfileRepository profiles,
    IBusinessReader reader,
    BusinessTypeCatalogue catalogue,
    BusinessPresenter presenter,
    ProfileTranslator translator,
    IKnownLanguages languages,
    ICurrentLocale current,
    INewTenantLocale spoken,
    ICurrentPrincipal caller,
    ICurrentRequestKey request,
    ICache cache,
    CacheKeys keys,
    TimeProvider time
) : ICommandHandler<CreateBusiness, Result<BusinessResponse>>
{
    public async ValueTask<Result<BusinessResponse>> Handle(CreateBusiness command, CancellationToken cancellationToken)
    {
        var (person, id, key) = (caller.Person(), caller.Business(), request.Key);
        var limit = await creations.HoldAsync(person, cancellationToken);
        var before = await creations.ReadAsync(person, key.Value, cancellationToken);

        // Its language was asked before there was one, to answer this very request or the one it repeats.
        await cache.InvalidateAsync(keys.For(BusinessLanguage.Name), cancellationToken);
        if (before.Made is { } made)
            return await AgainAsync(made, id, cancellationToken);

        var language = command.Language ?? current.Reader;
        var isSpoken = languages.Has(language);
        if (isSpoken)
            spoken.Settle(language);

        var offered = await catalogue.OfferedAsync(cancellationToken);
        var names = offered.ToDictionary(type => type.Code, type => type.Name, StringComparer.Ordinal);
        var unknownTypes = ProfileErrors.UnknownTypes(command.Types.Main, command.Types.Others, code =>
            names.ContainsKey(code.Value)
        );
        if (ProfileErrors.Together(unknownTypes, isSpoken ? null : ProfileErrors.UnknownLanguage) is { } wrong)
            return wrong;

        if (before.PrimaryOf >= limit)
            return BusinessErrors.LimitReached(limit);

        var now = time.GetUtcNow();
        var business = Business.Create(id, person, now);
        var profile = Profile.Of(
            id,
            new(command.Name, command.Types, language, command.Phrase, command.Description, command.Contact)
        );
        businesses.Add(business);
        profiles.Add(profile);
        creations.Keep(new(person, key.Value, key.RequestHash, id, now));
        await translator.AskAsync(profile, ProfileTexts.None, cancellationToken);

        return presenter.PresentNew(business, profile, code => names[code.Value]);
    }

    /// <summary>The request already created a business: it is answered as it is now, and nothing is created.</summary>
    private async Task<Result<BusinessResponse>> AgainAsync(
        CreationRequest made,
        BusinessId id,
        CancellationToken cancellationToken
    )
    {
        if (!string.Equals(made.RequestHash, request.Key.RequestHash, StringComparison.Ordinal))
            return RequestKeyErrors.Reused;

        // The first one ended after this one was given a business of its own. Sent again, it finds the right one.
        if (made.BusinessId != id)
            return RequestKeyErrors.InProgress;

        if (await reader.FindAsync(id, made.PersonId, cancellationToken) is not { } stored)
            return BusinessErrors.NotFound;

        // Whoever repeats it at once may have been told that the business had no language yet.
        spoken.Settle(stored.Profile.Language);
        return presenter.Present(stored);
    }
}
