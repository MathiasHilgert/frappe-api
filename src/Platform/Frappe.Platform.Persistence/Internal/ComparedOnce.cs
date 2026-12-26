namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// Compares every tracked entity with what was loaded, and stops it from being done again until it is disposed. A
/// handler with an external effect goes on with the same contexts, so they are left as they were.
/// </summary>
internal sealed class ComparedOnce : IDisposable
{
    private readonly (ModuleDbContext Context, bool Detects)[] _contexts;

    public ComparedOnce(IEnumerable<ModuleDbContext> contexts)
    {
        _contexts = [.. contexts.Select(context => (context, context.ChangeTracker.AutoDetectChangesEnabled))];
        // All of them first: one that fails must leave the others as they were.
        foreach (var (context, _) in _contexts)
            context.ChangeTracker.DetectChanges();

        foreach (var (context, _) in _contexts)
        {
            context.ChangeTracker.AutoDetectChangesEnabled = false;
            context.IsCompared = true;
        }
    }

    public void Dispose()
    {
        foreach (var (context, detects) in _contexts)
        {
            context.ChangeTracker.AutoDetectChangesEnabled = detects;
            context.IsCompared = false;
        }
    }
}
