namespace Frappe.Geo.Application.Addresses;

/// <summary>What an address provider answered.</summary>
/// <typeparam name="T">What it was asked for.</typeparam>
/// <param name="Outcome">How the call ended.</param>
/// <param name="Value">The answer, when it answered.</param>
internal sealed record ProviderAnswer<T>(ProviderOutcome Outcome, T? Value)
    where T : class
{
    public static ProviderAnswer<T> Unavailable { get; } = new(ProviderOutcome.Unavailable, null);

    public static ProviderAnswer<T> Unknown { get; } = new(ProviderOutcome.Unknown, null);

    public static ProviderAnswer<T> Of(T value) => new(ProviderOutcome.Answered, value);
}
