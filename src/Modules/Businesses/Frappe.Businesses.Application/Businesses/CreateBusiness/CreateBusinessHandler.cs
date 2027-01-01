using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Creations;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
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
    ProfileChoices choices,
    BusinessLanguage languages,
    BusinessPresenter presenter,
    ProfileTranslator translator,
    ICurrentPrincipal caller,
    ICurrentRequestKey request,
    TimeProvider time
) : ICommandHandler<CreateBusiness, Result<BusinessResponse>>
{
    public async ValueTask<Result<BusinessResponse>> Handle(CreateBusiness command, CancellationToken cancellationToken)
    {
        var (person, id, key) = (caller.Person(), caller.Business(), request.Key);
        var limit = await creations.HoldAsync(person, cancellationToken);
        var before = await creations.ReadAsync(person, key.Value, cancellationToken);

        // Its language was asked before there was one, to answer this very request or the one it repeats.
        await languages.ForgetAsync(cancellationToken);
        if (before.Made is { } made)
            return await AgainAsync(made, id, cancellationToken);

        // Before the types are read: they are named in it, unless the caller asked for another.
        var language = languages.Begin(command.Language);
        var names = await choices.ForNewAsync(command.Types, language, cancellationToken);
        if (names.IsFailure)
            return names.Error;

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

        return presenter.PresentNew(business, profile, code => names.Value[code.Value]);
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

        languages.GoOn(stored.Profile.Language);
        return presenter.Present(stored);
    }
}
