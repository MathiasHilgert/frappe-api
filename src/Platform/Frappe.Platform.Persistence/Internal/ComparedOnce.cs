namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// Compares every tracked entity with what was loaded, and stops EF Core from doing it again until it is disposed. A
/// handler with an external effect goes on with the same contexts, so they are left as they were.
/// </summary>
internal sealed class ComparedOnce : IDisposable
{
    private readonly ModuleDbContext[] _contexts;

    public ComparedOnce(IEnumerable<ModuleDbContext> contexts)
    {
        _contexts = [.. contexts.Where(context => context.ChangeTracker.AutoDetectChangesEnabled)];
        foreach (var context in _contexts)
        {
            context.ChangeTracker.DetectChanges();
            context.ChangeTracker.AutoDetectChangesEnabled = false;
        }
    }

    public void Dispose()
    {
        foreach (var context in _contexts)
            context.ChangeTracker.AutoDetectChangesEnabled = true;
    }
}
