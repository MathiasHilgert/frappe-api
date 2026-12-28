using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Presentation.Support;

/// <summary>The id of an account, as somebody types it.</summary>
internal static class PersonOption
{
    private const string InvalidCode = "businesses.person.invalid";

    public static Result<PersonId> Read(string? text) =>
        Guid.TryParseExact(text, "D", out var id)
            ? new PersonId(id)
            : Error.Validation(InvalidCode, "It is the id of an account, as show-business tells it.");
}
