using Frappe.Branches.IntegrationTests.Holidays;

namespace Frappe.Branches.IntegrationTests.Statements;

/// <summary>
/// A database of its own with the branches of many businesses, so PostgreSQL chooses how to read as it does with them
/// and not as it does with a handful of rows.
/// </summary>
public sealed class CrowdedApp : HolidaysApp
{
    private const string Crowd = """
        BEGIN;
        CREATE TEMPORARY TABLE crowd ON COMMIT DROP AS
            SELECT gen_random_uuid() AS id, business, number
            FROM (SELECT gen_random_uuid() AS business FROM generate_series(1, 2000)) AS businesses,
                 generate_series(1, 5) AS number;
        INSERT INTO branches.branches
            (id, tenant_id, name, folded_name, type, offers, country, locality_code, is_address_public, currency,
             created_at, created_by, modified_at, modified_by, version)
            SELECT id, business, 'Branch ' || number, 'branch ' || number, 'stand', '{pickup}', 'AR', 'AR-02000010', true, 'ARS',
                   now(), 'test', now(), 'test', 1
            FROM crowd;
        INSERT INTO branches.branch_profiles
            (id, tenant_id, language, created_at, created_by, modified_at, modified_by, version)
            SELECT id, business, 'es', now(), 'test', now(), 'test', 1 FROM crowd;
        INSERT INTO branches.branch_tags (branch_id, tenant_id, tag, position)
            SELECT id, business, tag, place FROM crowd, (VALUES ('wifi', 0), ('patio', 1)) AS said (tag, place);
        INSERT INTO branches.schedules (id, tenant_id, created_at, created_by, modified_at, modified_by, version)
            SELECT id, business, now(), 'test', now(), 'test', 1 FROM crowd;
        INSERT INTO branches.day_rules (schedule_id, tenant_id, from_day, time_zone, ends_at)
            SELECT id, business, '2026-01-01', 'America/Argentina/Buenos_Aires', '05:00' FROM crowd;
        INSERT INTO branches.stops
            (id, schedule_id, tenant_id, weekday, first_day, starts_at, ends_at, locality_code, is_public, cancelled, place)
            SELECT gen_random_uuid(), id, business, 2, '2026-01-01', '12:00', '15:00', 'AR-02000010', true, '{}', 'x' FROM crowd;
        INSERT INTO branches.holiday_questions
            (id, tenant_id, calendar, holiday_key, day, is_gone, created_at, created_by, modified_at, modified_by, version)
            SELECT gen_random_uuid(), business, 'AR', 'day-' || day, date '2030-01-01' + day, false,
                   now(), 'test', now(), 'test', 1
            FROM (SELECT DISTINCT business FROM crowd) AS businesses, generate_series(1, 10) AS day;
        INSERT INTO branches.holiday_answers (question_id, branch_id, tenant_id, asked_on)
            SELECT question.id, crowd.id, business, '2026-01-01' FROM crowd JOIN branches.holiday_questions AS question ON tenant_id = business;
        INSERT INTO branches.branch_attention (id, tenant_id, no_contact_at, created_at, created_by, modified_at, modified_by, version)
            SELECT id, business, now(), now(), 'test', now(), 'test', 1 FROM crowd;
        INSERT INTO branches.rosters (id, tenant_id, created_at, created_by, modified_at, modified_by, version)
            SELECT DISTINCT business, business, now(), 'test', now(), 'test', 1 FROM crowd;
        COMMIT;
        ANALYZE;
        """;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await ExecuteAsOwnerAsync(Crowd);
    }
}
