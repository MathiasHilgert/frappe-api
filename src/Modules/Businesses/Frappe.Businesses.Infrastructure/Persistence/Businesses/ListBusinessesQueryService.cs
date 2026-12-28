using System.Text.Json;
using Frappe.Businesses.Application.Businesses.ListBusinesses;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

/// <summary>
/// Starts from what one person owns, so it never reads the businesses of the rest. Names are in the order a person expects,
/// whatever the database was created with: <c>Ábaco</c> comes before <c>bar</c>, and <c>Zorba</c> after both.
/// </summary>
internal sealed class ListBusinessesQueryService(BusinessesDbContext context) : IListBusinessesQueryService
{
    public async Task<IReadOnlyList<OwnedBusiness>> ListAsync(
        PersonId owner,
        BusinessId? after,
        int take,
        CancellationToken cancellationToken
    )
    {
        var rows = await context
            .Database.SqlQuery<Row>(
                $"""
                SELECT business.id, card.name, card.main_type, type.name::text AS type_name, card.logo_url,
                       business.primary_owner_id = owner.person_id AS is_primary_owner,
                       business.closed_at, business.closes_on, business.suspended_at
                FROM businesses.owners AS owner
                JOIN businesses.businesses AS business ON business.id = owner.business_id
                JOIN businesses.cards AS card ON card.business_id = business.id
                JOIN businesses.business_types AS type ON type.id = card.main_type
                WHERE owner.person_id = {owner.Value}
                  AND business.archived_at IS NULL AND business.erased_at IS NULL
                  AND ({after?.Value}::uuid IS NULL OR (card.name COLLATE "und-x-icu", business.id) > (
                      SELECT last.name, last.business_id
                      FROM businesses.cards AS last
                      JOIN businesses.owners AS mine ON mine.business_id = last.business_id
                      WHERE last.business_id = {after?.Value} AND mine.person_id = {owner.Value}
                  ))
                ORDER BY card.name COLLATE "und-x-icu", business.id
                LIMIT {take}
                """
            )
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => row.ToBusiness())];
    }

    private sealed class Row
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string MainType { get; set; } = string.Empty;

        public string TypeName { get; set; } = string.Empty;

        public string? LogoUrl { get; set; }

        public bool IsPrimaryOwner { get; set; }

        public DateTimeOffset? ClosedAt { get; set; }

        public DateTimeOffset? ClosesOn { get; set; }

        public DateTimeOffset? SuspendedAt { get; set; }

        public OwnedBusiness ToBusiness() =>
            new(
                new(Id),
                Name,
                MainType,
                LocalizedText.FromStorage(JsonSerializer.Deserialize<Dictionary<string, string>>(TypeName)!),
                LogoUrl is null ? null : new(LogoUrl),
                new(ClosedAt, ClosesOn, SuspendedAt, ArchivedAt: null, ErasedAt: null),
                IsPrimaryOwner ? OwnerRole.PrimaryOwner : OwnerRole.Owner
            );
    }
}
