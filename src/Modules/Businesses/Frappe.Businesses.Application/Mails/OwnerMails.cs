using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Mails;

/// <summary>
/// Finds out who a mail about the owners of a business goes to. People are asked to Identity and not to the business: whoever
/// was taken out is told so. What a mail tells to every owner is for the ones of when it leaves, and not of when it was
/// sent.
/// </summary>
internal sealed class OwnerMails(IMailedBusinesses businesses, IIdentityFacade identity, ICurrentPrincipal caller)
{
    /// <summary>The language of an account, or the one of the business when nobody knows it.</summary>
    public static Locale LanguageOf(string? account, Locale business)
    {
        var known = Locale.Create(account);
        return known.IsSuccess ? known.Value : business;
    }

    /// <summary>A mail to the primary owner about somebody. None when one of the two cannot be read.</summary>
    public async ValueTask<Result<OwnerMail?>> ToPrimaryOwnerAsync(
        PersonId about,
        CancellationToken cancellationToken
    ) =>
        await businesses.FindAsync(caller.Business(), cancellationToken) is { PrimaryOwnerId: { } primary } business
            ? await FindAsync(business, primary, about, cancellationToken)
            : Result.Of<OwnerMail?>(null);

    /// <summary>
    /// A mail to an owner about whoever is the primary one, who may be themself. None when they own it no longer.
    /// </summary>
    public async ValueTask<Result<OwnerMail?>> AboutPrimaryOwnerAsync(
        PersonId to,
        CancellationToken cancellationToken
    ) =>
        await businesses.FindAsync(caller.Business(), cancellationToken) is { PrimaryOwnerId: { } primary } business
        && business.Owners.Contains(to)
            ? await FindAsync(business, to, primary, cancellationToken)
            : Result.Of<OwnerMail?>(null);

    /// <summary>A mail to an owner about somebody, who may be themself. None when they own it no longer.</summary>
    public async ValueTask<Result<OwnerMail?>> ToOwnerAsync(
        PersonId to,
        PersonId about,
        CancellationToken cancellationToken
    ) =>
        await businesses.FindAsync(caller.Business(), cancellationToken) is { } business && business.Owners.Contains(to)
            ? await FindAsync(business, to, about, cancellationToken)
            : Result.Of<OwnerMail?>(null);

    /// <summary>
    /// A mail to somebody about another, whether they own it or not. None when one of the two cannot be read.
    /// </summary>
    public async ValueTask<Result<OwnerMail?>> ToAsync(
        PersonId to,
        PersonId about,
        CancellationToken cancellationToken
    ) =>
        await businesses.FindAsync(caller.Business(), cancellationToken) is { } business
            ? await FindAsync(business, to, about, cancellationToken)
            : Result.Of<OwnerMail?>(null);

    private async ValueTask<Result<OwnerMail?>> FindAsync(
        MailedBusiness business,
        PersonId to,
        PersonId about,
        CancellationToken cancellationToken
    )
    {
        var people = await identity.ListPeopleAsync([.. new[] { to.Value, about.Value }.Distinct()], cancellationToken);
        if (people.IsFailure)
            return people.Error;

        var reader = people.Value.FirstOrDefault(person => person.Id == to.Value);
        var other = people.Value.FirstOrDefault(person => person.Id == about.Value);
        return reader is not null && other is not null
            ? new OwnerMail(reader, LanguageOf(reader.Language, business.Language), business, other)
            : Result.Of<OwnerMail?>(null);
    }
}
