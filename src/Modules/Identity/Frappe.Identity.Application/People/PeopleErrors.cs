using Frappe.Identity.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.People;

internal static class PeopleErrors
{
    public const string TooManyCode = "identity.people.too_many";

    public static readonly Error TooMany = Error.Validation(
        TooManyCode,
        $"One call answers about {IIdentityFacade.MaxPeople} people at most."
    );
}
