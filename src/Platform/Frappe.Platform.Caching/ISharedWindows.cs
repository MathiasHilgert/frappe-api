namespace Frappe.Platform.Caching;

/// <summary>
/// Counts what happens in a window of time, once for every replica: the limit of a caller is one for the platform,
/// however many processes answer it. The count lives in Valkey.
/// </summary>
public interface ISharedWindows
{
    /// <summary>
    /// Takes one from every window, or from none when one of them has none left. <see langword="null"/> when the
    /// store does not answer: the caller then counts on its own, and nothing fails because of the store.
    /// </summary>
    /// <param name="name">What is counted and for whom. It is kept as a hash, never as it is written.</param>
    /// <param name="windows">The windows of that name.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    ValueTask<WindowAnswer?> TakeAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// How long until one could be taken, without taking it. <see langword="null"/> when there is one now, and when the
    /// store does not answer.
    /// </summary>
    /// <param name="name">The name they are taken with.</param>
    /// <param name="windows">The same windows.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    ValueTask<TimeSpan?> WaitAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Forgets what those windows counted. It is for a count of failures, once whoever failed gets it right. Nothing
    /// fails when the store does not answer: the count then ends with its window.
    /// </summary>
    /// <param name="name">The name they were taken with.</param>
    /// <param name="windows">The same windows.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    ValueTask ForgetAsync(string name, IReadOnlyList<SharedWindow> windows, CancellationToken cancellationToken);
}
