using Frappe.Platform.Testing;

namespace Frappe.Identity.IntegrationTests;

/// <summary>A write that takes its time, for something else to happen in the middle of it.</summary>
internal static class SlowWrites
{
    /// <summary>The next write of that row takes half a second.</summary>
    /// <param name="app">Whose database it is.</param>
    /// <param name="table">Of the module.</param>
    /// <param name="write">UPDATE or DELETE.</param>
    /// <param name="row">Its id. No other row is slower.</param>
    public static Task SlowDownAsync(this FrappeApp app, string table, string write, Guid row) =>
        app.ExecuteAsOwnerAsync(
            $"""
            CREATE OR REPLACE FUNCTION public.slow_{row:N}() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
              PERFORM pg_sleep(0.5);
              IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
              RETURN NEW;
            END $$;
            CREATE TRIGGER slow_{row:N} BEFORE {write} ON identity.{table}
              FOR EACH ROW WHEN (OLD.id = '{row}') EXECUTE FUNCTION public.slow_{row:N}();
            """
        );

    /// <summary>Waits until that write has begun.</summary>
    public static Task SlowWriteBeganAsync(this FrappeApp app) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    "SELECT count(*) FROM pg_stat_activity WHERE wait_event = 'PgSleep' AND datname = current_database()"
                ) > 0,
            "the slow write begins"
        );
}
