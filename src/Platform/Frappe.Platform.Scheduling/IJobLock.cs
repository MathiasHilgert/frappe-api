namespace Frappe.Platform.Scheduling;

/// <summary>
/// Keeps two runs of one job apart across every host: a tick that finds the previous one still running, or being
/// recovered by another node, skips. Provided by the persistence capability.
/// </summary>
public interface IJobLock
{
    /// <summary>Takes the lock of a job without waiting for it.</summary>
    /// <returns>The held lock, released when disposed, or <see langword="null"/> when another run holds it.</returns>
    ValueTask<IAsyncDisposable?> TryAcquireAsync(string job, CancellationToken cancellationToken);
}
