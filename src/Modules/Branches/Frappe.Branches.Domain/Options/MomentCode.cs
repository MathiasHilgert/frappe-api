using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Options;

/// <summary>A moment of the day.</summary>
internal readonly record struct MomentCode(string Value) : IValueObject<string>
{
    public const string UnknownCode = "branches.moment.unknown";

    /// <summary>What is told of one that is on no list, or that nobody chooses any more.</summary>
    public static Error Unknown => Error.Validation(UnknownCode, "There is no such moment of the day.");

    public static Result<MomentCode> Create(string? value) =>
        OptionCode.IsOne(value) ? new MomentCode(value!) : Unknown;
}
