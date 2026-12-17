using Frappe.Platform.Primitives;

namespace Frappe.Platform.Persistence;

/// <summary>
/// A module's map from the name of a database constraint to the typed error a violation returns.
/// Every constraint a user can trigger has an entry; a violation of an unmapped constraint is a bug and throws.
/// </summary>
public interface IConstraintErrors
{
    IReadOnlyDictionary<string, Error> Map { get; }
}
