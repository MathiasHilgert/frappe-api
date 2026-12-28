namespace Frappe.Platform.Testing;

/// <summary>How PostgreSQL finds the rows of one table for a statement.</summary>
/// <param name="Table">The table, with its schema.</param>
/// <param name="Index">The index it goes through; <see langword="null"/> when it goes through none, or through several.</param>
/// <param name="Condition">What the index is asked; <see langword="null"/> when it is asked nothing.</param>
public sealed record TableRead(string Table, string? Index, string? Condition)
{
    /// <summary>Whether it reads every row: with no index, or one whose columns the statement does not ask for.</summary>
    public bool IsWhole => Condition is null;
}
