using Frappe.Identity.Domain.Registrations;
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
}
