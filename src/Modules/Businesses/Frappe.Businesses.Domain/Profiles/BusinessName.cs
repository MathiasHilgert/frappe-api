using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>What a business is called, as its sign says it.</summary>
internal sealed record BusinessName : IValueObject<string>
{
    public const int MaxLength = 80;
    public const string BlankCode = "businesses.business_name.blank";
    public const string TooLongCode = "businesses.business_name.too_long";
    public const string UnreadableCode = "businesses.business_name.unreadable";

    private BusinessName(string value) => Value = value;

    public string Value { get; }

    public static Result<BusinessName> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation(BlankCode, "A name cannot be blank.");

        var trimmed = value.Trim();
        if (WrittenText.LengthOf(trimmed) > MaxLength)
            return Error.Validation(TooLongCode, $"A name cannot be longer than {MaxLength} characters.");

        return WrittenText.IsPlain(trimmed)
            ? new BusinessName(trimmed)
            : Error.Validation(UnreadableCode, "A name cannot hold characters that nobody sees.");
    }

    public static BusinessName FromStorage(string value) => new(value);
}
