using Npgsql;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>What the database refuses by itself, whoever writes in it.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class BranchConstraintTests(BranchesApp app)
{
    [Test]
    [Arguments("launched_at = now(), first_launched_at = now(), offers = '{}'", "ck_branches_offers")]
    [Arguments("launched_at = now()", "ck_branches_launched")]
    [Arguments("closed_for_good_at = now()", "ck_branches_reason")]
    [Arguments("last_day = '2027-01-31'", "ck_branches_reason")]
    [Arguments("closing_reason = 'sold'", "ck_branches_reason")]
    public async Task BranchThatCannotBe_IsRefused(string change, string constraint)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        var refused = await Assert
            .That(async () =>
                await app.ExecuteAsOwnerAsync($"UPDATE branches.branches SET {change} WHERE id = '{branch.Id()}'")
            )
            .Throws<PostgresException>();

        await Assert.That(refused!.ConstraintName).IsEqualTo(constraint);
    }

    [Test]
    [Arguments(50)]
    [Arguments(501)]
    public async Task LimitOutOfRange_IsRefused(int limit)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await client.NewAsync();

        var refused = await Assert
            .That(async () =>
                await app.ExecuteAsOwnerAsync(
                    $"UPDATE branches.rosters SET raised_to = {limit} WHERE id = '{business.Value}'"
                )
            )
            .Throws<PostgresException>();

        await Assert.That(refused!.ConstraintName).IsEqualTo("ck_rosters_raised");
    }

    /// <summary>The few with a last day are looked for every day, among all the branches there are.</summary>
    [Test]
    public async Task BranchesWithALastDay_HaveAnIndexOfTheirOwn() =>
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    "SELECT count(*) FROM pg_indexes WHERE schemaname = 'branches' AND indexname = 'ix_branches_last_day'"
                )
            )
            .IsEqualTo(1);
}
