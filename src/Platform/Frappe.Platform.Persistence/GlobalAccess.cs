namespace Frappe.Platform.Persistence;

/// <summary>What the application may do with a table that belongs to no tenant.</summary>
public enum GlobalAccess
{
    /// <summary>
    /// The application only reads it. The Migrator writes it, from the module's <see cref="IReferenceData{TContext}"/>,
    /// or whoever runs the platform does by hand.
    /// </summary>
    ReadOnly = 0,

    /// <summary>The application writes it too, for example from a job that belongs to no tenant.</summary>
    ReadWrite = 1,

    /// <summary>
    /// The application writes it, and only its own module reads it: the rows are of people who exist before, or
    /// outside, any business. It is the only table of no tenant that may hold personal data.
    /// </summary>
    Private = 2,
}
