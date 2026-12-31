using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Options;

/// <summary>Why a branch closes.</summary>
internal readonly record struct ClosingReasonCode(string Value) : IValueObject<string>
{
    public const string UnknownCode = "branches.reason.unknown";
    public const string NotExpectedCode = "branches.reason.not_expected";

    /// <summary>What is told of one that is on no list, or that nobody chooses any more.</summary>
    public static Error Unknown => Error.Validation(UnknownCode, "There is no such reason to close.");

    /// <summary>What is told of one that comes with something that is open.</summary>
    public static Error NotExpected => Error.Validation(NotExpectedCode, "Only what is closed has a reason.");

    public static Result<ClosingReasonCode> Create(string? value) =>
        OptionCode.IsOne(value) ? new ClosingReasonCode(value!) : Unknown;
}
