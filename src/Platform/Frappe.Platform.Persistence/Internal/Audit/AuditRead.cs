using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>Where a read of the audit runs, and what it reaches.</summary>
internal sealed record AuditRead(NpgsqlConnection Connection, NpgsqlTransaction Transaction, AuditReach Reach);
