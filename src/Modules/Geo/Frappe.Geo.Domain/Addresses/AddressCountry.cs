using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Addresses;

/// <summary>The country of an address, as a request names it.</summary>
internal static class AddressCountry
{
    public static Result<CountryCode> Create(string? country) =>
        country is { Length: 2 } && country.All(char.IsAsciiLetter)
            ? CountryCode.From(country)
            : AddressErrors.CountryInvalid;
}
