using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects.Events;
using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects;

/// <summary>
/// Somebody who can act, and nothing else: only an id. A person also has an account, and whoever signs in with a
/// password has one. A subject with neither is valid: not everybody has a mail address.
/// </summary>
internal sealed class Subject : AggregateRoot<SubjectId>
{
    private readonly List<LegalAcceptance> _acceptances = [];

    private Subject(SubjectId id, DateTimeOffset sessionsValidFrom)
        : base(id) => SessionsValidFrom = sessionsValidFrom;

    /// <summary>No session counts whose holder last proved who they are before this.</summary>
    public DateTimeOffset SessionsValidFrom { get; private set; }

    /// <summary>The link they registered with, when they came with one. No other account is ever made with it.</summary>
    public AddressLinkId? LinkId { get; private set; }

    public Account? Account { get; private set; }

    public Password? Password { get; private set; }

    public IReadOnlyList<LegalAcceptance> Acceptances => _acceptances;

    public static Subject Create(SubjectId id, DateTimeOffset now) => new(id, now);

    /// <summary>
    /// The person who gave the code of a registration. The subject takes its id, so a registration makes one account
    /// however many times its code is given.
    /// </summary>
    public static Subject Register(Registration registration, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(registration);

        // They accepted when they registered, not when they gave the code.
        return Register(
            new(registration.Id.Value),
            registration.Registrant(),
            registration.PasswordHash,
            registration.RegisteredAt,
            now
        );
    }

    /// <summary>The person who has a link that was sent to their address: there is nothing left to prove.</summary>
    public static Subject RegisterInvited(
        SubjectId id,
        AddressLinkId link,
        Registrant registrant,
        PasswordHash passwordHash,
        DateTimeOffset now
    )
    {
        var subject = Register(id, registrant, passwordHash, acceptedAt: now, now);
        subject.LinkId = link;
        return subject;
    }

    /// <summary>
    /// Whether the password is still the one of that moment. Checking one takes a while, and somebody may have changed
    /// it in the meantime. The same password kept in another way is the same one.
    /// </summary>
    public bool StillHasPasswordOf(DateTimeOffset changedAt) => Password?.ChangedAt == changedAt;

    /// <summary>
    /// Another password, by somebody who is signed in. No session counts any more, in this same change: the one they
    /// use goes on because they prove who they are at that moment.
    /// </summary>
    public void ChangePassword(PasswordHash hash, DateTimeOffset now)
    {
        SetPassword(hash, now);
        SessionsValidFrom = now;
        Raise(new PasswordChanged(Id, now));
    }

    /// <summary>
    /// Another password, by somebody who gave the code sent to the address. No session counts any more, nor the one of
    /// whoever may have been in.
    /// </summary>
    public void ResetPassword(PasswordHash hash, DateTimeOffset now)
    {
        SetPassword(hash, now);
        SessionsValidFrom = now;
        Raise(new PasswordRecovered(Id, now));
    }

    /// <summary>Changes what is given of the account and leaves the rest.</summary>
    public void Describe(PersonName? givenName, FamilyNameChange familyName, Locale? locale, DateTimeOffset now)
    {
        if (Account!.Describe(givenName, familyName, locale))
            Raise(new ProfileChanged(Id, now));
    }

    /// <summary>The account has another address from now on.</summary>
    public void MoveTo(Email email, DateTimeOffset now)
    {
        Account!.MoveTo(email);
        Raise(new AccountMoved(Id, now));
    }

    /// <summary>Keeps that they accepted that version. Accepting it again changes nothing.</summary>
    public void Accept(LegalDocumentKind kind, DocumentVersion version, DateTimeOffset now)
    {
        if (_acceptances.Exists(one => one.Kind == kind && one.Version == version))
            return;

        _acceptances.Add(LegalAcceptance.Of(kind, version, now));
        Raise(new LegalDocumentAccepted(Id, kind, version, now));
    }

    /// <summary>
    /// Undoes a change of address that its owner did not make. Whoever made it knows the password, or chose it, and
    /// may be signed in: the password is gone and every session ends. The owner chooses another with a code.
    /// </summary>
    public void GiveBackTo(Email previous, DateTimeOffset takenAt, DateTimeOffset now)
    {
        MoveTo(previous, now);
        Password = null;
        SessionsValidFrom = now;
        Raise(new AccountGivenBack(Id, takenAt, now));
    }

    private static Subject Register(
        SubjectId id,
        Registrant registrant,
        PasswordHash passwordHash,
        DateTimeOffset acceptedAt,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(registrant);
        var subject = Create(id, now);
        subject.Account = Account.Of(registrant.GivenName, registrant.FamilyName, registrant.Email, registrant.Locale);
        subject.Password = Password.Set(passwordHash, now);
        subject.Raise(new AccountRegistered(id, now));
        subject.Accept(LegalDocumentKind.Terms, registrant.Terms, acceptedAt);
        subject.Accept(LegalDocumentKind.Privacy, registrant.Privacy, acceptedAt);
        return subject;
    }

    private void SetPassword(PasswordHash hash, DateTimeOffset now)
    {
        if (Password is null)
            Password = Password.Set(hash, now);
        else
            Password.Change(hash, now);
    }
}
