using System.Diagnostics.CodeAnalysis;

namespace Frappe.Platform.Domain;

/// <summary>What to do with a field that may be empty: leave it as it is, take it away or put another.</summary>
/// <typeparam name="T">What the field holds.</typeparam>
public readonly record struct Change<T>
    where T : class
{
    private Change(T? value)
    {
        IsMade = true;
        Value = value;
    }

    /// <summary>Whether there is anything to do: nobody has to say what stays.</summary>
    public bool IsMade { get; }

    /// <summary>What the field holds afterwards; none when it is taken away.</summary>
    public T? Value { get; }

    /// <summary>Puts this in the field, or empties it.</summary>
    /// <param name="value">What the field will hold.</param>
    [SuppressMessage(
        "Design",
        "CA1000:Do not declare static members on generic types",
        Justification = "It is written once for each field, next to the type of the field."
    )]
    public static Change<T> To(T? value) => new(value);

    /// <summary>What the field holds after the change, when it holds this now.</summary>
    /// <param name="now">What it holds now.</param>
    public T? Over(T? now) => IsMade ? Value : now;
}
