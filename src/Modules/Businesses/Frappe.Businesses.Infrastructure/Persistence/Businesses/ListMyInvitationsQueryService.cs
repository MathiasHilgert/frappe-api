using System.Text.Json;
using Frappe.Businesses.Application.Invitations.ListMyInvitations;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

/// <summary>Starts from one address, by its hash, so it never reads the invitations of the rest.</summary>
internal sealed class ListMyInvitationsQueryService(BusinessesDbContext context, IPersonalLookup lookup)
    : IListMyInvitationsQueryService
{
    public async Task<IReadOnlyList<WaitingInvitation>> ListAsync(
        InvitedEmail email,
        DateTimeOffset now,
        OwnerInvitationId? after,
        int take,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(email);
        var address = lookup.HashInNoTenant(email.Value);
        var rows = await context
            .Database.SqlQuery<Row>(
                $"""
                SELECT invitation.id, invitation.business_id, card.name, card.main_type, type.name::text AS type_name, card.logo_url,
                       invitation.expires_at
                FROM businesses.owner_invitations AS invitation
                JOIN businesses.businesses AS business ON business.id = invitation.business_id
                JOIN businesses.cards AS card ON card.business_id = business.id
                JOIN businesses.business_types AS type ON type.id = card.main_type
                WHERE invitation.email_lookup = {address}
                  AND invitation.ended_at IS NULL AND invitation.refused_at IS NULL AND invitation.expires_at > {now}
                  AND business.closed_at IS NULL AND business.suspended_at IS NULL
                  AND business.archived_at IS NULL AND business.erased_at IS NULL
                  AND ({after?.Value}::uuid IS NULL OR invitation.id < {after?.Value})
                ORDER BY invitation.id DESC
                LIMIT {take}
                """
            )
            .ToListAsync(cancellationToken);
        return
        [
            .. rows.Select(row => new WaitingInvitation(
                row.Id,
                row.BusinessId,
                row.Name,
                row.MainType,
                LocalizedText.FromStorage(JsonSerializer.Deserialize<Dictionary<string, string>>(row.TypeName)!),
                row.LogoUrl is null ? null : new(row.LogoUrl),
                row.ExpiresAt
            )),
        ];
    }

    private sealed class Row
    {
        public Guid Id { get; set; }

        public Guid BusinessId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string MainType { get; set; } = string.Empty;

        public string TypeName { get; set; } = string.Empty;

        public string? LogoUrl { get; set; }

        public DateTimeOffset ExpiresAt { get; set; }
    }
}
