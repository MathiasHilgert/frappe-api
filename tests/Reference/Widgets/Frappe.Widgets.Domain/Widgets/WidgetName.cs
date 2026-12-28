using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Widgets;

internal sealed record WidgetName : IValueObject<string>
{
    public const int MaxLength = 80;
    public const string BlankCode = "widgets.widget_name.blank";
    public const string TooLongCode = "widgets.widget_name.too_long";

    private WidgetName(string value) => Value = value;

    public string Value { get; }

    public static Result<WidgetName> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation(BlankCode, "A name cannot be blank.");

        var trimmed = value.Trim();
        return WrittenText.LengthOf(trimmed) <= MaxLength
            ? new WidgetName(trimmed)
            : Error.Validation(TooLongCode, $"A name cannot be longer than {MaxLength} characters.");
    }

    public static WidgetName FromStorage(string value) => new(value);
}
