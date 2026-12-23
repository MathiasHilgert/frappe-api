using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Persistence;

/// <summary>How the audit is reached by whoever looks after it.</summary>
public sealed class AuditorOptions
{
    public const string Section = "Audit:Auditor";

    /// <summary>
    /// The connection string of the auditor role: it reads the audit of everybody and ends what is over. Only the Jobs host
    /// is given it: an attack on the Api can neither read what is of others nor touch its own trail.
    /// </summary>
    [Required]
    public string ConnectionString { get; set; } = string.Empty;
}
