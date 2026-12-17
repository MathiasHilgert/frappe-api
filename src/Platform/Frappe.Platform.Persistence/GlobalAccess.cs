namespace Frappe.Platform.Persistence;

/// <summary>What the application may do with a table that belongs to no tenant.</summary>
public enum GlobalAccess
{
    /// <summary>Only the Migrator writes it, from the module's <see cref="IReferenceData{TContext}"/>.</summary>
    ReadOnly = 0,

    /// <summary>The application writes it too, for example from a job that belongs to no tenant.</summary>
    ReadWrite = 1,
}
