namespace Frappe.Platform.Persistence.Internal.Personal;

/// <summary>A column that holds the ciphertext of a personal value.</summary>
/// <param name="Table">The schema-qualified table, as it is part of every ciphertext of the column.</param>
/// <param name="QuotedTable">The same table, quoted for SQL.</param>
/// <param name="Name">The column.</param>
/// <param name="Key">The columns of the table's primary key, in order.</param>
/// <param name="IsOfNoTenant">Whether the table is a <see cref="GlobalAccess.Private"/> one, whose rows no tenant has.</param>
internal sealed record PersonalColumn(
    string Table,
    string QuotedTable,
    string Name,
    IReadOnlyList<string> Key,
    bool IsOfNoTenant
);
