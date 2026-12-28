namespace Frappe.Media.Infrastructure.Worker;

/// <summary>What the Worker is asked for.</summary>
/// <param name="Source">Where it reads what was uploaded.</param>
/// <param name="MaxBytes">The biggest file it opens.</param>
/// <param name="Outputs">The copies it writes.</param>
/// <param name="Inline">The PNG it answers with; none when it is not needed.</param>
internal sealed record WorkerOrder(
    Uri Source,
    long MaxBytes,
    IReadOnlyList<WorkerOrder.Output> Outputs,
    WorkerOrder.Picture? Inline
)
{
    internal sealed record Output(Uri Url, int Width);

    internal sealed record Picture(int Width);
}
