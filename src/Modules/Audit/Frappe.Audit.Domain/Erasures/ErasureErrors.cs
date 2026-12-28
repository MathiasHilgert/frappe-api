using Frappe.Platform.Primitives;

namespace Frappe.Audit.Domain.Erasures;

internal static class ErasureErrors
{
    public const string NotFoundCode = "audit.erasure.not_found";
    public const string NotByHandCode = "audit.erasure.not_by_hand";
    public const string IncompleteCode = "audit.erasure.incomplete";

    /// <summary>A whole tenant leaves every module or none, and whoever erases it asks for that.</summary>
    public static readonly Error NotByHand = Error.Conflict(
        NotByHandCode,
        "The audit of a business is emptied when the business is erased, and never by hand: run erase-business."
    );

    /// <summary>The entries are empty, and nobody can say that nothing else of them is left.</summary>
    public static readonly Error Incomplete = Error.Conflict(
        IncompleteCode,
        "Their entries are empty. Something that waits to be told cannot be read, and may name them: run it again in two days."
    );

    public static Error NotFound(ErasureId id) => Error.NotFound(NotFoundCode, $"There is no erasure {id.Value}.");
}
