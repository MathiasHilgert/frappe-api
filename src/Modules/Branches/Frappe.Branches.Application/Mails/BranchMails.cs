using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Businesses.Contracts;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Mails;

/// <summary>Sends the mails about a branch to every owner of its business, and finds out what each one says.</summary>
internal sealed class BranchMails(
    IBranchReader branches,
    IBusinessesFacade businesses,
    IIdentityFacade identity,
    ICurrentPrincipal caller,
    IMessageSender sender
)
{
    /// <summary>
    /// One message for each owner, also whoever did it: the mail of one that fails is sent again alone.
    /// </summary>
    /// <param name="notificationOf">Makes the one of an owner, from their id and the id of whoever did it.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async ValueTask<Result> SendToOwnersAsync(
        Func<Guid, Guid, INotification> notificationOf,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(notificationOf);
        var who = Guid.Parse(caller.SubjectId!);
        return await SendToOwnersAsync(owner => [notificationOf(owner, who)], cancellationToken);
    }

    /// <summary>The same of what nobody did, for as many branches as it happened to.</summary>
    public async ValueTask<Result> SendToOwnersAsync(
        Func<Guid, IEnumerable<INotification>> notificationsOf,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(notificationsOf);
        var owners = await businesses.ListOwnersAsync(cancellationToken);
        if (owners.IsFailure)
            return owners.Error;

        foreach (var notification in owners.Value.SelectMany(notificationsOf))
            sender.Send(notification);

        return Result.Success;
    }

    /// <summary>
    /// What a mail says when it is about to leave. None when there is nobody to write to any more: they left, they own
    /// the business no longer, or the branch or its business is gone.
    /// </summary>
    public async ValueTask<Result<MailedBranch?>> FindAsync(
        BranchId branch,
        Guid to,
        Guid by,
        CancellationToken cancellationToken
    )
    {
        if (await branches.FindAsync(branch, cancellationToken) is not { } stored)
            return Result.Of<MailedBranch?>(null);

        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error.Kind is ErrorKind.NotFound ? Result.Of<MailedBranch?>(null) : business.Error;

        // It says what the business and the branch are now, which is for their owners of now.
        var owners = await businesses.ListOwnersAsync(cancellationToken);
        if (owners.IsFailure)
            return owners.Error;

        if (!owners.Value.Contains(to))
            return Result.Of<MailedBranch?>(null);

        var logo = await businesses.GetMailLogoAsync(cancellationToken);
        if (logo.IsFailure)
            return logo.Error;

        var people = await identity.ListPeopleAsync([.. new[] { to, by }.Distinct()], cancellationToken);
        if (people.IsFailure)
            return people.Error;

        var reader = people.Value.FirstOrDefault(person => person.Id == to);
        var other = people.Value.FirstOrDefault(person => person.Id == by);
        if (reader is null || other is null)
            return Result.Of<MailedBranch?>(null);

        return new MailedBranch(
            reader,
            other,
            LanguageOf(reader.Language, business.Value.Language),
            stored,
            business.Value.Name,
            logo.Value?.ToArray()
        );
    }

    /// <summary>The language of an account, or the one of the business when nobody knows it.</summary>
    private static Locale LanguageOf(string? account, string business)
    {
        var known = Locale.Create(account);
        return known.IsSuccess ? known.Value : Locale.Create(business).Value;
    }
}
