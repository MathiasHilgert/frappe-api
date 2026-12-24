using System.Globalization;
using Frappe.Platform.Application.Abstractions.Auditing;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// The periods that ended, by what the job that ends them signed. A setting says that one is over, and so may whoever writes in
/// the database: neither explains that it is gone.
/// </summary>
internal sealed class EndedPeriods
{
    private const string SelectAll = $"SELECT branch, starts, signature FROM {PlatformSchema.Name}.{AuditSchema.Ended}";

    private readonly Dictionary<(AuditBranch Branch, DateOnly Starts), Lazy<bool>> _periods = [];

    /// <summary>What is signed when a period ends.</summary>
    public static string TextOf(AuditBranch branch, DateOnly starts) =>
        // It is no JSON, so its signature is of no seal.
        string.Create(
            CultureInfo.InvariantCulture,
            $"ended\n{Naming.SnakeCase(branch.ToString())}\n{starts:yyyy-MM-dd}"
        );

    public static async Task<EndedPeriods> ReadAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        AuditSigner signer,
        CancellationToken cancellationToken
    )
    {
        EndedPeriods ended = new();
        await using var command = new NpgsqlCommand(SelectAll, connection, transaction);
        await using var row = await command.ExecuteReaderAsync(cancellationToken);
        while (await row.ReadAsync(cancellationToken))
        {
            if (!Enum.TryParse<AuditBranch>(row.GetString(0), ignoreCase: true, out var branch))
                continue;

            var starts = await row.GetFieldValueAsync<DateOnly>(1, cancellationToken);
            var signature = row.GetString(2);
            // There are years of them, and a seal asks for few.
            ended._periods[(branch, starts)] = new(() => signer.IsSigned(TextOf(branch, starts), signature));
        }

        return ended;
    }

    /// <summary>Whether the month, or the week of addresses, a moment is of ended.</summary>
    public bool Holds(AuditBranch branch, DateTimeOffset at)
    {
        var day = DateOnly.FromDateTime(at.UtcDateTime);
        var starts =
            branch == AuditBranch.Address ? day.AddDays(-(((int)day.DayOfWeek + 6) % 7)) : new(day.Year, day.Month, 1);
        return _periods.TryGetValue((branch, starts), out var isSigned) && isSigned.Value;
    }
}
