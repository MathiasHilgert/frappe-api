namespace Frappe.Platform.Persistence;

/// <summary>
/// Reads a personal value of a <see cref="GlobalAccess.Private"/> table for whoever reads the row with SQL. An entity
/// decrypts its own.
/// </summary>
public interface IPersonalReader
{
    /// <summary>The text of a stored value; <see langword="null"/> when the column holds none.</summary>
    /// <param name="table">The table, with its schema: <c>identity.accounts</c>.</param>
    /// <param name="column">The column.</param>
    /// <param name="rowId">The key of the row.</param>
    /// <param name="stored">What the column holds.</param>
    string? ReadInNoTenant(string table, string column, Guid rowId, string? stored);
}
