namespace Frappe.Identity.Application.Legal;

/// <summary>What people accept today.</summary>
internal interface ICurrentLegalDocuments
{
    /// <summary>The last version of each document published at <paramref name="now"/>.</summary>
    Task<IReadOnlyList<CurrentLegalDocument>> ListAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
