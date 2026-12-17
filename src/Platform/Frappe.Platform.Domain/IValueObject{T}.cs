namespace Frappe.Platform.Domain;

/// <summary>
/// A single-value value object. The platform applies storage and JSON converters to it by convention:
/// it reads <see cref="Value"/> and rebuilds the object through its static <c>FromStorage</c> method
/// (typed ids through their constructor).
/// </summary>
/// <typeparam name="T">The primitive type the value object wraps.</typeparam>
public interface IValueObject<out T>
{
    T Value { get; }
}
