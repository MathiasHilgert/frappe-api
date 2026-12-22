using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects;

/// <summary>What is known of a subject that is a person. No two of them have the same address.</summary>
internal sealed class Account
{
    private Account(Locale locale) => Locale = locale;

    public PersonName? GivenName { get; private set; }

    public PersonName? FamilyName { get; private set; }

    public Email? Email { get; private set; }

    /// <summary>The language they are written in.</summary>
    public Locale Locale { get; private set; }

    public static Account Of(PersonName givenName, PersonName? familyName, Email email, Locale locale) =>
        new(locale)
        {
            GivenName = givenName,
            FamilyName = familyName,
            Email = email,
        };

    /// <summary>Changes what is given and leaves the rest. Says whether anything is another thing now.</summary>
    public bool Describe(PersonName? givenName, FamilyNameChange familyName, Locale? locale)
    {
        var before = (GivenName, FamilyName, Locale);
        GivenName = givenName ?? GivenName;
        FamilyName = familyName.Apply(FamilyName);
        Locale = locale ?? Locale;
        return before != (GivenName, FamilyName, Locale);
    }

    public void MoveTo(Email email) => Email = email;
}
