using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Branches;

/// <summary>What a branch is called next to the name of its business: <c>Palermo</c>. It is never translated.</summary>
internal sealed record BranchName : IValueObject<string>
{
    public const int MaxLength = 80;
    public const string BlankCode = "branches.branch_name.blank";
    public const string TooLongCode = "branches.branch_name.too_long";
    public const string UnreadableCode = "branches.branch_name.unreadable";

    private BranchName(string value) => Value = value;

    public string Value { get; }

    /// <summary>
    /// What two names are compared by: <c>CÓRDOBA</c> and <c>cordoba</c> are the same, and so are two that only differ in how
    /// many spaces are between their words, which nobody sees.
    /// </summary>
    public string Folded =>
        SearchText.Fold(string.Join(' ', Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

    public static Result<BranchName> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation(BlankCode, "A name cannot be blank.");

        var trimmed = value.Trim();
        if (WrittenText.LengthOf(trimmed) > MaxLength)
            return Error.Validation(TooLongCode, $"A name cannot be longer than {MaxLength} characters.");

        return WrittenText.IsPlain(trimmed)
            ? new BranchName(trimmed)
            : Error.Validation(UnreadableCode, "A name cannot hold characters that nobody sees.");
    }

    public static BranchName FromStorage(string value) => new(value);
}
