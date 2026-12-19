using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Addresses;

internal static class AddressErrors
{
    public const string CountryInvalidCode = "geo.addresses.country_invalid";

    public const string TextInvalidCode = "geo.addresses.text_invalid";

    public const string SessionInvalidCode = "geo.addresses.session_invalid";

    public const string SuggestionInvalidCode = "geo.addresses.suggestion_invalid";

    public static readonly Error CountryInvalid = Error.Validation(
        CountryInvalidCode,
        "country must be the two letters of a country's code."
    );

    public static readonly Error TextInvalid = Error.Validation(
        TextInvalidCode,
        $"text must have {AddressText.ShortestLength} to {AddressText.LongestLength} characters, none of them a control one."
    );

    public static readonly Error SessionInvalid = Error.Validation(
        SessionInvalidCode,
        $"session must have at most {AddressSession.LongestLength} letters, digits, hyphens or underscores."
    );

    public static readonly Error SuggestionInvalid = Error.Validation(
        SuggestionInvalidCode,
        "suggestion must be the id of a suggestion, as it was given."
    );
}
