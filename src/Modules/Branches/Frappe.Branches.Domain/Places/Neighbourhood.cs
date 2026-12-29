using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Places;

/// <summary>
/// The area a branch says it is in. With the city, it is all that others see of an address that is not public.
/// </summary>
internal sealed record Neighbourhood : IValueObject<string>
{
    public const int MaxLength = 80;
    public const string InvalidCode = "branches.neighbourhood.invalid";

    private Neighbourhood(string value) => Value = value;

    public string Value { get; }

    public static Result<Neighbourhood> Create(string? value)
    {
        var line = AddressLine.Create(value, MaxLength);
        return line.IsSuccess ? new Neighbourhood(line.Value) : Error.Validation(InvalidCode, line.Error.Message);
    }

    public static Neighbourhood FromStorage(string value) => new(value);
}
