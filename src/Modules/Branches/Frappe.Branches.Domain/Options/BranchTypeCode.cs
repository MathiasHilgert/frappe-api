using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Options;

/// <summary>A type of branch.</summary>
internal readonly record struct BranchTypeCode(string Value) : IValueObject<string>
{
    public const string UnknownCode = "branches.type.unknown";

    /// <summary>What is told of one that is on no list, or that nobody chooses any more.</summary>
    public static Error Unknown => Error.Validation(UnknownCode, "There is no such type of branch.");

    public static Result<BranchTypeCode> Create(string? value) =>
        OptionCode.IsOne(value) ? new BranchTypeCode(value!) : Unknown;
}
