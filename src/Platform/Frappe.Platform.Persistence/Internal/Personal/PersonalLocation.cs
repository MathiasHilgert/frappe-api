using System.Text;

namespace Frappe.Platform.Persistence.Internal.Personal;

/// <summary>Where a personal value is stored. Together with the tenant it is the ciphertext's associated data.</summary>
/// <param name="Table">The schema-qualified table.</param>
/// <param name="Column">The column.</param>
/// <param name="RowId">The primary key of the row.</param>
internal readonly record struct PersonalLocation(string Table, string Column, string RowId)
{
    public byte[] AssociatedData(Guid tenant) => Encoding.UTF8.GetBytes($"{tenant:D}|{Table}|{Column}|{RowId}");

    public override string ToString() => $"{Table}.{Column} ({RowId})";
}
