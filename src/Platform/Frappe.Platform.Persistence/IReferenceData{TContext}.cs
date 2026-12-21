namespace Frappe.Platform.Persistence;

/// <summary>
/// Rows a module ships with its code. The Migrator loads them on every run, after the migrations and before any host
/// starts, as the owner of the tables. It is not for a table whose rows somebody writes by hand: it would undo them.
/// The platform finds the implementations in the module's assemblies.
/// </summary>
/// <typeparam name="TContext">The module's DbContext.</typeparam>
public interface IReferenceData<in TContext>
    where TContext : ModuleDbContext
{
    /// <summary>
    /// Brings the tables to what the code says, from whatever they hold. It only changes the context: the Migrator
    /// saves and commits everything the module loads at once, or nothing.
    /// </summary>
    Task LoadAsync(TContext context, CancellationToken cancellationToken);
}
