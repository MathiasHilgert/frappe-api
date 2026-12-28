using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Creations;
using Frappe.Platform.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Creations;

internal sealed class CreationRepository(BusinessesDbContext context, TimeProvider time) : ICreationRepository
{
    public async ValueTask<Result<Guid>> FindOrNewAsync(
        PersonId person,
        string key,
        CancellationToken cancellationToken
    )
    {
        var made = await context
            .CreationRequests.AsNoTracking()
            .Where(request => request.PersonId == person && request.Key == key)
            .Select(request => new
            {
                request.BusinessId,
                IsEntered = context.Businesses.Any(business =>
                    business.Id == request.BusinessId
                    && business.ArchivedAt == null
                    && business.ErasedAt == null
                    && business.Owners.Any(owner => owner.PersonId == person)
                ),
            })
            .SingleOrDefaultAsync(cancellationToken);
        return made switch
        {
            null => BusinessId.New().Value,
            { IsEntered: true } => made.BusinessId.Value,
            _ => BusinessErrors.NotFound,
        };
    }

    public async Task<int> HoldAsync(PersonId person, CancellationToken cancellationToken)
    {
        // An update that changes nothing holds the row as any other does, also the first time, when it has to be written.
        var now = time.GetUtcNow();
        var limits = await context
            .Database.SqlQuery<int>(
                $"""
                INSERT INTO businesses.creation_limits
                    (person_id, version, created_at, created_by, modified_at, modified_by)
                VALUES ({person.Value}, 1, {now}, 'system', {now}, 'system')
                ON CONFLICT (person_id) DO UPDATE SET person_id = EXCLUDED.person_id
                RETURNING coalesce(raised_to, {CreationLimit.Default}) AS "Value"
                """
            )
            .ToListAsync(cancellationToken);
        return limits.Single();
    }

    // It runs once the row of the person is held, so it sees what whoever held it before left.
    public async Task<CreationsSoFar> ReadAsync(PersonId person, string key, CancellationToken cancellationToken)
    {
        var rows = await context
            .Database.SqlQuery<Row>(
                $"""
                SELECT made.request_hash, made.business_id, made.created_at,
                       (SELECT count(*)::int FROM businesses.businesses
                        WHERE primary_owner_id = {person.Value}
                          AND archived_at IS NULL AND erased_at IS NULL) AS primary_of
                FROM (VALUES (1)) AS always
                LEFT JOIN businesses.creation_requests AS made
                    ON made.person_id = {person.Value} AND made.key = {key}
                """
            )
            .ToListAsync(cancellationToken);
        var row = rows.Single();
        var made = row is { RequestHash: { } hash, BusinessId: { } business, CreatedAt: { } createdAt }
            ? new CreationRequest(person, key, hash, new(business), createdAt)
            : null;
        return new(made, row.PrimaryOf);
    }

    public void Keep(CreationRequest request) => context.CreationRequests.Add(request);

    // The row is held and read again: the first statement writes it when nobody had looked at it before.
    public async Task<CreationLimit> HoldLimitAsync(PersonId person, CancellationToken cancellationToken)
    {
        await HoldAsync(person, cancellationToken);
        return await context.CreationLimits.SingleAsync(limit => limit.Id == person, cancellationToken);
    }

    private sealed class Row
    {
        public string? RequestHash { get; set; }

        public Guid? BusinessId { get; set; }

        public DateTimeOffset? CreatedAt { get; set; }

        public int PrimaryOf { get; set; }
    }
}
