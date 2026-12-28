namespace Frappe.Businesses.IntegrationTests.Statements;

/// <summary>
/// A database of its own with the businesses of many people, so PostgreSQL chooses how to read as it does with them and
/// not as it does with a handful of rows.
/// </summary>
public sealed class CrowdedApp : BusinessesApp
{
    private const string Crowd = """
        BEGIN;
        CREATE TEMPORARY TABLE crowd ON COMMIT DROP AS
            SELECT gen_random_uuid() AS id, gen_random_uuid() AS person, number FROM generate_series(1, 5000) AS number;
        INSERT INTO businesses.businesses
            (id, primary_owner_id, created_at, created_by, modified_at, modified_by, version)
            SELECT id, person, now(), 'test', now(), 'test', 1 FROM crowd;
        INSERT INTO businesses.owners (business_id, person_id, since) SELECT id, person, now() FROM crowd;
        INSERT INTO businesses.cards (business_id, name, main_type, language)
            SELECT id, 'Business ' || number, 'bar', 'es' FROM crowd;
        INSERT INTO businesses.creation_requests (person_id, key, request_hash, business_id, created_at)
            SELECT person, id::text, 'hash', id, now() FROM crowd;
        INSERT INTO businesses.creation_limits (person_id, version, created_at, created_by, modified_at, modified_by)
            SELECT person, 1, now(), 'test', now(), 'test' FROM crowd;
        INSERT INTO businesses.owner_invitations
            (id, business_id, invited_by, number, expires_at, ended_at, email_lookup)
            SELECT gen_random_uuid(), id, person, 1,
                   CASE WHEN number % 500 = 0 THEN now() ELSE now() + interval '7 days' END,
                   CASE WHEN number % 3 = 0 THEN now() END,
                   decode(md5(id::text), 'hex')
            FROM crowd;
        COMMIT;
        ANALYZE;
        """;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await ExecuteAsOwnerAsync(Crowd);
    }
}
