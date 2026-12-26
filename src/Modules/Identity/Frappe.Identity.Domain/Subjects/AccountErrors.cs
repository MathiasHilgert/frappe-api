using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Subjects;

internal static class AccountErrors
{
    public const string NotFoundCode = "identity.account.not_found";

    public const string UnknownLanguageCode = "identity.account.unknown_language";

    /// <summary>Not everybody who signs in is a person with an account.</summary>
    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "Whoever is signed in has no account.");

    /// <summary>A person is written in the language they choose, so it is one the platform has.</summary>
    public static readonly Error UnknownLanguage = Error.Validation([
        new FieldError("locale", UnknownLanguageCode, "The platform has nothing in this language."),
    ]);
}
