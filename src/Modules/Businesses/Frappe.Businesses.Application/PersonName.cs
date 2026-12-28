using Frappe.Identity.Contracts;

namespace Frappe.Businesses.Application;

/// <summary>What a person is called, whole.</summary>
internal static class PersonName
{
    public static string Of(IdentityPerson person) =>
        person.FamilyName is { } family ? $"{person.GivenName} {family}" : person.GivenName;
}
