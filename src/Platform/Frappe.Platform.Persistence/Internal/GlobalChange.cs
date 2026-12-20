using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>That a person changed a row every business reads, for <see cref="GlobalChangeLog"/>.</summary>
/// <param name="Schema">The schema of the table.</param>
/// <param name="Table">The table of the row.</param>
/// <param name="RowId">The key of the row, as the database stores it.</param>
/// <param name="Change">What happened to the row: one of the constants of <see cref="GlobalChangeLog"/>.</param>
/// <param name="Subject">The person, as the identity module knows them.</param>
/// <param name="TenantId">The business the person was working in, if any.</param>
internal sealed record GlobalChange(
    string Schema,
    string Table,
    string RowId,
    string Change,
    string Subject,
    TenantId? TenantId
);
