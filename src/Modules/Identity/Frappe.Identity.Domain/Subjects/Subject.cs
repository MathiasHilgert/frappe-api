using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.PasswordResets;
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
        var subject = Create(new(registration.Id.Value), now);
        subject.Account = Account.Of(
            registration.GivenName!,
            registration.FamilyName,
            registration.Email!,
            registration.Locale
        );
        subject.Password = Password.Set(registration.PasswordHash, now);
        subject._acceptances.AddRange(registration.Acceptances());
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
        Raise(new PasswordChanged(Id));
    }

    /// <summary>
    /// Whether what a session asked for at that moment still counts. Once every session ended it does not: whoever
    /// asked may have been somebody else, whose mail is still a genuine one that the owner may answer.
    /// </summary>
    public bool StillCounts(DateTimeOffset askedAt) => askedAt >= SessionsValidFrom;

    {
        SetPassword(hash, now);
        SessionsValidFrom = now;
    }

    private void SetPassword(PasswordHash hash, DateTimeOffset now)
    {
        if (Password is null)
            Password = Password.Set(hash, now);
        else
            Password.Change(hash, now);
    }

    /// <summary>Keeps that they accepted that version. Accepting it again changes nothing.</summary>
    public void Accept(LegalDocumentKind kind, DocumentVersion version, DateTimeOffset now)
    {
        if (!_acceptances.Exists(one => one.Kind == kind && one.Version == version))
            _acceptances.Add(LegalAcceptance.Of(kind, version, now));
    }

    /// <summary>
    /// Undoes a change of address that its owner did not make. Whoever made it knows the password, or chose it, and
    /// may be signed in: the password is gone and every session ends. The owner chooses another with a code.
    /// </summary>
    public void GiveBackTo(Email previous, DateTimeOffset now)
    {
        Account!.MoveTo(previous);
        Password = null;
        SessionsValidFrom = now;
    }
}
