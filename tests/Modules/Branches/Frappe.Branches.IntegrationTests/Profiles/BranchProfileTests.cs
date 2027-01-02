using System.Net;
using System.Text.Json;
using Frappe.Branches.Application.Descriptions.KeepTranslations;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Npgsql;

namespace Frappe.Branches.IntegrationTests.Profiles;

/// <summary>What a branch tells of itself changes apart from what it is: each has a version of its own.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerClass)]
public sealed class BranchProfileTests(BranchesApp app)
{
    private static readonly string[] Wifi = ["wifi"];

    /// <summary>Two owners who read the same and touch different things do not stop each other.</summary>
    [Test]
    public async Task ProfileAndBranch_ChangeAtOnce_AndNeitherIsStaleForTheOther()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var told = await client.EditProfileAsync(branch, new { tags = Wifi });
        using var renamed = await client.EditAsync(branch, new { name = "Belgrano" });
        var read = await client.JsonAsync($"branches/{branch.Id()}");
        using var toldAgain = await client.EditProfileAsync(read, new { language = "en" });
        using var late = await client.EditProfileAsync(read, new { language = "es" });

        await Assert
            .That((told.StatusCode, renamed.StatusCode, toldAgain.StatusCode))
            .IsEqualTo((HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.NoContent));
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert
            .That((read.Text("name"), read.GetProperty("profile").Line("tags")))
            .IsEqualTo(("Belgrano", "wifi"));
    }

    /// <summary>They change places row by row, and two are never in the same one at the end.</summary>
    [Test]
    public async Task Tags_AreReadInTheOrderTheyWereSaidLast()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        List<string> read = [];

        foreach (
            var said in new[]
            {
                "wifi pets_allowed patio",
                "patio wifi pets_allowed",
                "pets_allowed patio",
                "wifi pets_allowed patio",
                string.Empty,
            }
        )
        {
            using var told = await client.EditProfileAsync(
                branch,
                new { tags = said.Split(' ', StringSplitOptions.RemoveEmptyEntries) }
            );
            told.EnsureSuccessStatusCode();
            branch = await client.JsonAsync($"branches/{branch.Id()}");
            read.Add(branch.GetProperty("profile").Line("tags"));
        }

        await Assert
            .That(string.Join('|', read))
            .IsEqualTo("wifi pets_allowed patio|patio wifi pets_allowed|pets_allowed patio|wifi pets_allowed patio|");
    }

    /// <summary>
    /// Whoever copies a branch waits for whoever is changing its tags, and takes the ones that one left: read with the row
    /// that is waited for, they would be the ones from before.
    /// </summary>
    [Test]
    [NotInParallel(nameof(BranchProfileTests))]
    public async Task TagsThatChange_WhileTheBranchIsCopied_AreCopiedAsTheyWereLeft()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var told = await client.EditProfileAsync(branch, new { tags = Wifi });
        told.EnsureSuccessStatusCode();
        await using NpgsqlConnection gate = new(app.OwnerConnectionString);
        await gate.OpenAsync();
        await using var held = await gate.BeginTransactionAsync();
        await using (
            NpgsqlCommand change = new(
                """
                WITH held AS (SELECT id, tenant_id FROM branches.branch_profiles WHERE id = $1 FOR UPDATE)
                INSERT INTO branches.branch_tags (branch_id, tenant_id, tag, position)
                SELECT id, tenant_id, 'pets_allowed', 1 FROM held
                """,
                gate,
                held
            )
        )
        {
            change.Parameters.Add(new() { Value = branch.Id() });
            await change.ExecuteNonQueryAsync();
        }

        var copying = CopyAsync();
        await WaitingAsync(1);
        await held.CommitAsync();

        await Assert.That(await copying).IsEqualTo("wifi pets_allowed");

        async Task<string> CopyAsync()
        {
            using var copied = await client.PostOnceAsync(
                "branches",
                new
                {
                    name = "Centro",
                    locality = BranchSteps.BuenosAires,
                    copyFrom = branch.Id(),
                }
            );
            return (await copied.JsonAsync()).GetProperty("profile").Line("tags");
        }
    }

    /// <summary>Whoever writes them: here, the owner of the tables. The last one is of the branch and of another business.</summary>
    [Test]
    [Arguments("tenant_id, 'nowhere', 1", "fk_branch_tags_tags_tag")]
    [Arguments("tenant_id, 'pets_allowed', 0", "uq_branch_tags_position")]
    [Arguments("tenant_id, 'wifi', 1", "pk_branch_tags")]
    [Arguments("gen_random_uuid(), 'pets_allowed', 1", "fk_branch_tags_branch_profiles_tenant_id_branch_id")]
    public async Task TagThatCannotBe_IsRefusedByPostgreSQL(string row, string constraint)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var told = await client.EditProfileAsync(branch, new { tags = Wifi });
        told.EnsureSuccessStatusCode();

        var refused = await Assert
            .That(() =>
                app.ExecuteAsOwnerAsync(
                    $"""
                    INSERT INTO branches.branch_tags (branch_id, tenant_id, tag, position)
                    SELECT id, {row} FROM branches.branches WHERE id = '{branch.Id()}'
                    """
                )
            )
            .Throws<PostgresException>();

        await Assert.That(refused?.ConstraintName).IsEqualTo(constraint);
    }

    /// <summary>A machine that ends its work never makes an owner read the branch again to change what it is.</summary>
    [Test]
    public async Task TranslationOfAMachine_DoesNotStopWhoeverEditsTheBranch()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        using var told = await client.EditProfileAsync(branch, new { description = "Un patio con parra" });
        told.EnsureSuccessStatusCode();
        var read = await client.JsonAsync($"branches/{branch.Id()}");
        var original = TranslatedText
            .Write(
                Locale.Create("es-AR").Value,
                TranslatableText.Create("Un patio con parra").Value,
                TranslationMode.Automatic
            )
            .Fingerprint;

        var kept = await app.SystemFor(business)
            .SendAsync<KeepTranslations, Result>(
                new(new(branch.Id()), [new(Locale.Create("en").Value, "A yard", original)])
            );
        using var renamed = await client.EditAsync(read, new { name = "Belgrano" });
        var after = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(kept.Value!.IsSuccess).IsTrue();
        await Assert.That(renamed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(VersionOf(after)).IsEqualTo(VersionOf(read) + 1);
    }

    /// <summary>The branch has those fields no more, and says so instead of leaving them out.</summary>
    [Test]
    [Arguments("language", "en")]
    [Arguments("description", "Un patio")]
    [Arguments("tags", null)]
    [Arguments("contact", null)]
    public async Task WhatIsOfTheProfile_IsRefusedInTheBranch(string field, string? value)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var refused = await client.EditAsync(
            branch,
            new Dictionary<string, object?>(StringComparer.Ordinal) { [field] = value }
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    /// <summary>Its profile goes with it, whatever version each of them has.</summary>
    [Test]
    public async Task BranchWhoseProfileChanged_IsDeletedWithItsOwnVersion()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var told = await client.EditProfileAsync(branch, new { description = "Un patio con parra" });
        told.EnsureSuccessStatusCode();

        using var deleted = await client.ChangeAsync(HttpMethod.Delete, branch);

        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM branches.branch_profiles WHERE id = '{branch.Id()}'"
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task ProfileOfAnotherBusiness_IsNotThere()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        using var other = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var refused = await other.EditProfileAsync(branch, new { language = "en" });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ProfileOfABranchClosedForGood_IsNotEdited()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        await app.CloseForGoodAsync(branch.Id());

        using var refused = await client.EditProfileAsync(branch, new { tags = Wifi });

        await Assert.That(await refused.ProblemAsync()).Contains("branches.branch.closed_for_good");
    }

    /// <summary>
    /// Whoever puts it in service saw a contact, and whoever takes it away comes at the same time: they take turns, so
    /// there is never a branch in service that nobody can call.
    /// </summary>
    [Test]
    [NotInParallel(nameof(BranchProfileTests))]
    public async Task ContactTakenAway_WhileTheBranchIsPutInService_WaitsItsTurn()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        app.Businesses.Say(
            business,
            KnownBusinesses.Usual with
            {
                Contact = new(null, null, null, null, null, null, null, null),
            }
        );
        var branch = await client.ReadyAsync(await client.NewAsync());
        using var reached = await client.EditProfileAsync(branch, new { contact = new { phone = "+5491155550009" } });
        reached.EnsureSuccessStatusCode();
        branch = await client.JsonAsync($"branches/{branch.Id()}");

        // The launch has looked at the contact already when it waits for the hours.
        await using NpgsqlConnection gate = new(app.OwnerConnectionString);
        await gate.OpenAsync();
        await using var held = await gate.BeginTransactionAsync();
        await using (NpgsqlCommand hold = new("SELECT 1 FROM branches.schedules WHERE id = $1 FOR UPDATE", gate, held))
        {
            hold.Parameters.Add(new() { Value = branch.Id() });
            await hold.ExecuteNonQueryAsync();
        }

        var launching = LaunchAsync();
        await WaitingAsync(1);
        var taking = TakeAwayAsync();
        await WaitingAsync(2);
        await held.RollbackAsync();

        await Assert.That(await launching).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await taking).Contains("branches.branch.required_in_service");
        await Assert.That((await client.JsonAsync($"branches/{branch.Id()}")).Line("missing")).IsEmpty();

        async Task<HttpStatusCode> LaunchAsync()
        {
            using var launched = await client.ActAsync(HttpMethod.Post, branch, "launch");
            return launched.StatusCode;
        }

        async Task<string> TakeAwayAsync()
        {
            using var taken = await client.EditProfileAsync(branch, new { contact = new { phone = (string?)null } });
            return await taken.ProblemAsync();
        }
    }

    /// <summary>
    /// Whoever edits the profile holds it and saw a branch that works, and whoever closes it comes at the same time: they
    /// take turns, so nobody hears of what a branch tells after hearing that it closed for good.
    /// </summary>
    [Test]
    [NotInParallel(nameof(BranchProfileTests))]
    public async Task BranchClosedForGood_WhileItsProfileIsEdited_WaitsItsTurn()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = await client.ReadyAsync(await client.NewAsync());
        using var launched = await client.ActAsync(HttpMethod.Post, branch, "launch");
        launched.EnsureSuccessStatusCode();
        branch = await client.JsonAsync($"branches/{branch.Id()}");

        // Somebody edits the profile: they hold its row until they end.
        await using NpgsqlConnection gate = new(app.OwnerConnectionString);
        await gate.OpenAsync();
        await using var held = await gate.BeginTransactionAsync();
        await using (
            NpgsqlCommand hold = new(
                "SELECT 1 FROM branches.branch_profiles WHERE id = $1 FOR NO KEY UPDATE",
                gate,
                held
            )
        )
        {
            hold.Parameters.Add(new() { Value = branch.Id() });
            await Assert.That(await hold.ExecuteScalarAsync()).IsEqualTo(1);
        }

        var closing = CloseAsync();
        await FrappeApp.WaitUntilAsync(
            async () => closing.IsCompleted || await IsWaitedForAsync(),
            "the closure, which ends or waits for the profile"
        );
        var early = closing.IsCompleted ? await closing : (HttpStatusCode?)null;
        await held.RollbackAsync();

        await Assert.That(early).IsNull();
        await Assert.That(await closing).IsEqualTo(HttpStatusCode.NoContent);

        async Task<HttpStatusCode> CloseAsync()
        {
            using var closed = await client.ActAsync(HttpMethod.Post, branch, "closure", new { reason = "sold" });
            return closed.StatusCode;
        }

        async Task<bool> IsWaitedForAsync() =>
            await app.ScalarAsOwnerAsync<long>(
                $"SELECT count(*) FROM pg_stat_activity WHERE {gate.ProcessID} = ANY(pg_blocking_pids(pid))"
            ) > 0;
    }

    private static long VersionOf(JsonElement branch) =>
        branch.GetProperty("profile").GetProperty("version").GetInt64();

    /// <summary>Waits until so many wait for a row of the module.</summary>
    private Task WaitingAsync(int count) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"""
                    SELECT count(*) FROM pg_stat_activity
                    WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%branches.%'
                    """
                ) >= count,
            "the ones that wait"
        );
}
