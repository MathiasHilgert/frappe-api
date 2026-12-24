using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Registrations.Events;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Registrations;

/// <summary>
/// Somebody who says an address is theirs, until the code sent there proves it. There may be several of one address,
/// each with its own password: nobody keeps an address from its owner by registering it first.
/// </summary>
[NotAudited("Anybody can ask for one, and it is gone in a day. The account it leads to is recorded.")]
internal sealed class Registration : AggregateRoot<RegistrationId>
{
    private Registration(
        RegistrationId id,
        PasswordHash passwordHash,
        Locale locale,
        DocumentVersion terms,
        DocumentVersion privacy,
        DateTimeOffset registeredAt
    )
        : base(id)
    {
        PasswordHash = passwordHash;
        Locale = locale;
        Terms = terms;
        Privacy = privacy;
        RegisteredAt = registeredAt;
    }

    public PersonName? GivenName { get; private set; }

    public PersonName? FamilyName { get; private set; }

    public Email? Email { get; private set; }

    public PasswordHash PasswordHash { get; private set; }

    /// <summary>The language they registered in.</summary>
    public Locale Locale { get; private set; }

    /// <summary>The version of the terms they accepted.</summary>
    public DocumentVersion Terms { get; private set; }

    /// <summary>The version of the privacy policy they accepted.</summary>
    public DocumentVersion Privacy { get; private set; }

    public DateTimeOffset RegisteredAt { get; private set; }

    public EmailCode Code { get; private set; } = null!;

    public static Registration Start(
        RegistrationId id,
        Registrant registrant,
        PasswordHash passwordHash,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(registrant);
        Registration registration = new(id, passwordHash, registrant.Locale, registrant.Terms, registrant.Privacy, now)
        {
            GivenName = registrant.GivenName,
            FamilyName = registrant.FamilyName,
            Email = registrant.Email,
            Code = EmailCode.First(now),
        };
        registration.Raise(new RegistrationCodeDue(registration.Id));
        return registration;
    }

    public Result SendCodeAgain(DateTimeOffset now)
    {
        var sent = Code.SendAgain(now);
        if (sent.IsSuccess)
            Raise(new RegistrationCodeDue(Id));

        return sent;
    }

    public Result CountTry(Guid attempt, DateTimeOffset now) => Code.CountTry(attempt, now);

    /// <summary>They accepted when they registered, not when they gave the code.</summary>
    public IEnumerable<LegalAcceptance> Acceptances() =>
        [
            LegalAcceptance.Of(LegalDocumentKind.Terms, Terms, RegisteredAt),
            LegalAcceptance.Of(LegalDocumentKind.Privacy, Privacy, RegisteredAt),
        ];
}
