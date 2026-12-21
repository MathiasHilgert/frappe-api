using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Recoveries;

/// <summary>What somebody who runs the platform writes of a case. It may tell of a person.</summary>
[Personal]
internal sealed record OperatorNote : IValueObject<string>
{
    public const int MaxLength = 500;
    public const string InvalidCode = "identity.operator_note.invalid";

    private OperatorNote(string value) => Value = value;

    public string Value { get; }

    public static Result<OperatorNote> Create(string? value) =>
        value?.Trim() is { Length: > 0 and <= MaxLength } note
            ? new OperatorNote(note)
            : Error.Validation(InvalidCode, "It is needed, and has up to 500 characters.");

    public static OperatorNote FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";
}
