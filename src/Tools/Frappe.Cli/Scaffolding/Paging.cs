namespace Frappe.Cli.Scaffolding;

/// <summary>How a list is read: with a cursor, or by page number.</summary>
internal enum Paging
{
    Cursor = 0,
    Offset = 1,
}
