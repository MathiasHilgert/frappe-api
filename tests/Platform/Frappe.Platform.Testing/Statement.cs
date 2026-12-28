using Npgsql;

namespace Frappe.Platform.Testing;

/// <summary>What a module asked the database at once: one command, and so one trip, though it saves many rows.</summary>
/// <param name="Schema">The schema of the module that asked, which is its name.</param>
/// <param name="Text">The SQL.</param>
/// <param name="Parameters">The values it was sent with.</param>
public sealed record Statement(string Schema, string Text, IReadOnlyList<NpgsqlParameter> Parameters)
{
    public override string ToString() => $"[{Schema}] {Text}";
}
