using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Ledger;

/// <summary>What a line of the ledger says happened.</summary>
internal sealed record LedgerKind : IValueObject<string>
{
    public const int MaxLength = 64;
    public const string InvalidCode = "widgets.ledger_kind.invalid";

    public static readonly LedgerKind Assembled = new("assembled");
    public static readonly LedgerKind Inspected = new("inspected");

    private const string StatusPrefix = "status:";

    private LedgerKind(string value) => Value = value;

    public string Value { get; }

    /// <summary>A change of status, as another message named it.</summary>
    public static Result<LedgerKind> OfStatus(string status) => Create(StatusPrefix + status);

    public static Result<LedgerKind> Create(string value) =>
        value.Length is > 0 and <= MaxLength && !value.Any(char.IsWhiteSpace)
            ? new LedgerKind(value)
            : Error.Validation(InvalidCode, $"A ledger kind is a word of up to {MaxLength} characters.");

    public static LedgerKind FromStorage(string value) => new(value);
}
