namespace Frappe.Businesses.Domain.Profiles;

/// <summary>What to do with a field that may be empty: leave it as it is, take it away or put another.</summary>
/// <typeparam name="T">What the field holds.</typeparam>
internal readonly record struct Change<T>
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

    public static Change<T> To(T? value) => new(value);

    /// <summary>What the field holds after the change, when it holds this now.</summary>
    public T? Over(T? now) => IsMade ? Value : now;
}
