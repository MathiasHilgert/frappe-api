using System.Runtime.CompilerServices;

namespace Frappe.Platform.Http;

/// <summary>
/// The body of a <c>PATCH</c> with fields that may be empty. Leaving one out keeps what there is, and sending it as
/// <see langword="null"/> takes it away: once it is read both are <see langword="null"/>, so it remembers which ones came.
/// </summary>
public abstract class PartialRequest
{
    private readonly HashSet<string> _sent = new(StringComparer.Ordinal);

    /// <summary>Whether the body had that property, with a value or without one.</summary>
    /// <param name="property">The name of the property: <c>nameof(Phrase)</c>.</param>
    public bool IsSent(string property) => _sent.Contains(property);

    /// <summary>What a property keeps when the body has it: <c>init => field = Sent(value);</c>.</summary>
    /// <typeparam name="T">The type of the property.</typeparam>
    /// <param name="value">What came.</param>
    /// <param name="property">Its name, which the compiler gives.</param>
    protected T Sent<T>(T value, [CallerMemberName] string property = "")
    {
        _sent.Add(property);
        return value;
    }
}
