using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Domain.Requests;

/// <summary>
/// Which text it is, in the words of the module that has it: <c>widgets.widget.description:7</c>. One request waits for
/// each, so what changes on its own has one of its own.
/// </summary>
internal sealed record RequestSubject : IValueObject<string>
{
    public const int MaxLength = 200;
    public const string InvalidCode = "translations.request_subject.invalid";

    private RequestSubject(string value) => Value = value;

    public string Value { get; }

    /// <summary>The module that has the text, which its subject starts with.</summary>
    public Asker Asker =>
        Value.IndexOf('.', StringComparison.Ordinal) is var end and > 0 ? Asker.Of(Value[..end]) : Asker.Unknown;

    public static Result<RequestSubject> Create(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= MaxLength
            ? new RequestSubject(value)
            : Error.Validation(InvalidCode, $"A subject has 1 to {MaxLength} characters.");

    public static RequestSubject FromStorage(string value) => new(value);
}
