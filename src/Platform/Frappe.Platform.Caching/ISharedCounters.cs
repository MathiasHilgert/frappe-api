namespace Frappe.Platform.Caching;

/// <summary>
/// Numbers that every replica adds to together. They live in Valkey, which may drop one or start again from nothing: whoever
/// needs to know that writes down elsewhere that there is one.
/// </summary>
public interface ISharedCounters
{
    /// <summary>Adds one and says how many there are now; <see langword="null"/> when the store does not answer.</summary>
    /// <param name="id">Which one. The store shows it as it is given: hash with a key what may say who.</param>
    /// <param name="lifetime">How long it is kept, from the first one.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    ValueTask<long?> AddAsync(string id, TimeSpan lifetime, CancellationToken cancellationToken);

    /// <summary>
    /// How many there are: zero when the store has none, and <see langword="null"/> when it does not answer.
    /// </summary>
    ValueTask<long?> ReadAsync(string id, CancellationToken cancellationToken);

    /// <summary>Forgets it. When the store does not answer, it ends with its lifetime.</summary>
    ValueTask ForgetAsync(string id, CancellationToken cancellationToken);
}
