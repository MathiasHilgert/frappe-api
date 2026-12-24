using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Persistence;

/// <summary>What the seals of the audit are signed with.</summary>
public sealed class AuditSealOptions
{
    public const string Section = "Audit:Seals";

    /// <summary>
    /// The private key, 256 bits in base 64. Only the Jobs host is given it, and whoever has it and the database can write
    /// another history: it is kept where the database is not. Its public half, which anybody may have, is shown by
    /// <c>verify-audit</c>. It is never changed: a seal of another key is taken for a forged one.
    /// </summary>
    [Required]
    public string SigningKey { get; set; } = string.Empty;
}
