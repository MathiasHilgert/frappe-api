using System.Text;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Domain;

/// <summary>
/// What the audit finds something by: a kind of actor or of thing, an action, or the id of one. It names nobody. Text that
/// is empty, that holds a control character, that is no valid Unicode or that is longer than anything the audit keeps finds
/// nothing, so it is none.
/// </summary>
internal sealed record AuditKey : IValueObject<string>
{
    public const int MaxLength = 200;
    public const string InvalidCode = "audit.key.invalid";
    public const string KindMissingCode = "audit.key.kind_missing";

    private AuditKey(string value) => Value = value;

    public string Value { get; }

    public static Result<AuditKey> Create(string? value) =>
        value is { Length: > 0 and <= MaxLength } && value.EnumerateRunes().All(IsText)
            ? new AuditKey(value)
            : Error.Validation(InvalidCode, $"It must have from 1 to {MaxLength} characters, and none of control.");

    /// <summary>One that may be left out.</summary>
    public static Result<AuditKey?> Optional(string? value)
    {
        if (value is null)
            return Result.Of<AuditKey?>(null);

        var key = Create(value);
        return key.IsSuccess ? Result.Of<AuditKey?>(key.Value) : key.Error;
    }

    /// <summary>The kind of what an id names. The same id may be of two kinds, so one is never given alone.</summary>
    public static Result<AuditKey?> KindOf(string? kind, string? id) =>
        kind is null && id is not null ? Error.Validation(KindMissingCode, "An id needs its kind.") : Optional(kind);

    public static AuditKey FromStorage(string value) => new(value);

    // Half a character is read as this one.
    private static bool IsText(Rune rune) => !Rune.IsControl(rune) && rune != Rune.ReplacementChar;
}
