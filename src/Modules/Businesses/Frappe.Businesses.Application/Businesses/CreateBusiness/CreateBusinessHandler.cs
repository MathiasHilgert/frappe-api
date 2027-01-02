using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.CreateBusiness;

/// <summary>
/// The turn of the person is taken first: a request that is sent again is answered with what it made, and two businesses
/// never take the last place.
/// </summary>
internal sealed class CreateBusinessHandler(
    CreationTurns turns,
    IBusinessRepository businesses,
    IProfileRepository profiles,
    ProfileChoices choices,
    BusinessLanguage languages,
    BusinessPresenter presenter,
    ProfileTranslator translator,
    ICurrentPrincipal caller,
    ICurrentRequestKey request
) : ICommandHandler<CreateBusiness, Result<BusinessResponse>>
{
    public async ValueTask<Result<BusinessResponse>> Handle(CreateBusiness command, CancellationToken cancellationToken)
    {
        var (person, id, key) = (caller.Person(), caller.Business(), request.Key);
        var turn = await turns.TakeAsync(person, id, key, cancellationToken);

        // Its language was asked before there was one, to answer this very request or the one it repeats.
        await languages.ForgetAsync(cancellationToken);
        if (turn.Again is { } again)
            return again.IsSuccess ? AnswerAgain(again.Value) : again.Error;

        // Before the types are read: they are named in it, unless the caller asked for another.
        var language = languages.Begin(command.Language);
        var names = await choices.ForNewAsync(command.Types, language, cancellationToken);
        if (names.IsFailure)
            return names.Error;

        if (turn.IsFull)
            return BusinessErrors.LimitReached(turn.Limit);

        var business = Business.Create(id, person, turn.At);
        var profile = Profile.Of(
            id,
            new(command.Name, command.Types, language, command.Phrase, command.Description, command.Contact)
        );
        businesses.Add(business);
        profiles.Add(profile);
        turns.Keep(person, id, key, turn);
        await translator.AskAsync(profile, ProfileTexts.None, cancellationToken);

        return presenter.PresentNew(business, profile, code => names.Value[code.Value]);
    }

    /// <summary>The request already created a business: it is answered as it is now.</summary>
    private BusinessResponse AnswerAgain(StoredBusiness stored)
    {
        languages.GoOn(stored.Profile.Language);
        return presenter.Present(stored);
    }
}
