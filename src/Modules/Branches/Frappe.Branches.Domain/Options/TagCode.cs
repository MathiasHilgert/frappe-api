using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Options;

/// <summary>Something a branch says of itself.</summary>
internal readonly record struct TagCode(string Value) : IValueObject<string>
{
    public const string UnknownCode = "branches.tag.unknown";

    /// <summary>What is told of one that is on no list, or that nobody chooses any more.</summary>
    public static Error Unknown => Error.Validation(UnknownCode, "There is no such tag.");

    public static Result<TagCode> Create(string? value) => OptionCode.IsOne(value) ? new TagCode(value!) : Unknown;
}
