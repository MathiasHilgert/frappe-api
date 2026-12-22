using Frappe.Platform.Caching;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A store that is out of reach.</summary>
internal sealed class NoWindows : ISharedWindows
{
    public ValueTask<WindowAnswer?> TakeAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    ) => ValueTask.FromResult<WindowAnswer?>(null);

    public ValueTask<TimeSpan?> WaitAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    ) => ValueTask.FromResult<TimeSpan?>(null);

    public ValueTask ForgetAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    ) => ValueTask.CompletedTask;
}
