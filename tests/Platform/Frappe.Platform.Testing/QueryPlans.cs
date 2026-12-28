using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Npgsql;

namespace Frappe.Platform.Testing;

/// <summary>Asks PostgreSQL how it would run what a module asked, without running it.</summary>
public static class QueryPlans
{
    /// <summary>
    /// How each table of a statement is read, as the role of the hosts and in one tenant. A test has a handful of rows,
    /// which PostgreSQL rather reads whole, so it is told to avoid that: whatever is still read whole has no index.
    /// </summary>
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "The SQL is one a module already sent, with its values as parameters."
    )]
    public static async Task<IReadOnlyList<TableRead>> ReadsOfAsync(
        this FrappeApp app,
        TenantId? tenant,
        Statement statement
    )
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(statement);

        await using var connection = new NpgsqlConnection(app.RuntimeConnectionString);
        await connection.OpenAsync();

        // Never committed: a command of several statements would explain the first and run the others.
        await using var transaction = await connection.BeginTransactionAsync();
        await using (
            var prepare = new NpgsqlCommand(
                "SELECT set_config('enable_seqscan', 'off', true), set_config('app.tenant_id', $1, true)",
                connection,
                transaction
            )
        )
        {
            prepare.Parameters.Add(new() { Value = tenant?.ToString() ?? string.Empty });
            await prepare.ExecuteNonQueryAsync();
        }

        await using var explain = new NpgsqlCommand(
            $"EXPLAIN (FORMAT JSON, VERBOSE) {statement.Text}",
            connection,
            transaction
        );
        explain.Parameters.AddRange(statement.Parameters.Select(parameter => parameter.Clone()).ToArray());
        using var plan = JsonDocument.Parse((string)(await explain.ExecuteScalarAsync())!);
        return [.. ReadsOf(plan.RootElement[0].GetProperty("Plan"))];
    }

    private static IEnumerable<TableRead> ReadsOf(JsonElement node)
    {
        // The table of a bitmap is on one node, and its indexes on the ones below.
        if (TextOf(node, "Relation Name") is { } table && TextOf(node, "Node Type") is not "ModifyTable")
        {
            yield return new(
                $"{TextOf(node, "Schema")}.{table}",
                TextOf(node, "Index Name"),
                TextOf(node, "Index Cond") ?? TextOf(node, "Recheck Cond")
            );
        }

        if (!node.TryGetProperty("Plans", out var below))
            yield break;

        foreach (var read in below.EnumerateArray().SelectMany(ReadsOf))
            yield return read;
    }

    private static string? TextOf(JsonElement node, string name) =>
        node.TryGetProperty(name, out var value) ? value.GetString() : null;
}
