using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Rosters;

/// <summary>
/// How many branches support lets a business have. It may be corrected later, up or down as far as the one of everybody, and no
/// business loses a branch it has.
/// </summary>
internal sealed record RaisedMaximum : IValueObject<int>
{
    public const string InvalidCode = "branches.limit.invalid";

    private RaisedMaximum(int value) => Value = value;

    public int Value { get; }

    public static Result<RaisedMaximum> Create(int? value) =>
        value is >= Roster.Default and <= Roster.Highest
            ? new RaisedMaximum(value.Value)
            : Error.Validation(InvalidCode, $"It is a number from {Roster.Default} to {Roster.Highest}.");
}
