using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Creations;

/// <summary>
/// A limit somebody is given over the one of everybody. It may be corrected later, up or down as far as that one, and nobody
/// loses a business they have.
/// </summary>
internal sealed record RaisedLimit : IValueObject<int>
{
    /// <summary>The most it is raised to. Nobody runs so many, and one more zero typed by mistake is told.</summary>
    public const int Highest = 1_000;

    public const string InvalidCode = "businesses.creation_limit.invalid";

    private RaisedLimit(int value) => Value = value;

    public int Value { get; }

    public static Result<RaisedLimit> Create(int? limit) =>
        limit is >= CreationLimit.Default and <= Highest
            ? new RaisedLimit(limit.Value)
            : Error.Validation(InvalidCode, $"It is a number from {CreationLimit.Default} to {Highest}.");

    public static RaisedLimit FromStorage(int value) => new(value);
}
