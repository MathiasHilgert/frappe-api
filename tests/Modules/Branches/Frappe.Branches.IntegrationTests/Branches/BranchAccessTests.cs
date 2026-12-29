using System.Net;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>Who may do what, and that nobody learns of the branches of another business.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class BranchAccessTests(BranchesApp app)
{
    private const string View = "branches.branch.view";
    private const string Edit = "branches.branch.edit";
    private const string Create = "branches.branch.create";

    [Test]
    [Arguments("", 403, 403, 403, 403)]
    [Arguments(View, 200, 403, 403, 403)]
    [Arguments(Edit, 403, 204, 403, 403)]
    [Arguments(Create, 403, 403, 201, 204)]
    public async Task EachAct_AsksForItsPermission(string permission, int read, int edit, int create, int delete)
    {
        var business = await app.NewTenantAsync();
        using var owner = app.Owner(business);
        var branch = await owner.NewAsync();
        using var client = app.HttpFor(business, permission.Length == 0 ? [] : [permission]);

        using var reading = await client.GetAsync(BranchSteps.At($"branches/{branch.Id()}"));
        using var listing = await client.GetAsync(BranchSteps.At("branches"));
        using var editing = await client.EditAsync(branch, new { name = "Palermo" });
        using var creating = await client.CreateAsync("Belgrano");
        using var deleting = await client.ChangeAsync(HttpMethod.Delete, branch);

        await Assert
            .That(((int)reading.StatusCode, (int)listing.StatusCode, (int)editing.StatusCode, (int)creating.StatusCode))
            .IsEqualTo((read, read, edit, create));
        await Assert.That((int)deleting.StatusCode).IsEqualTo(delete);
    }

    [Test]
    public async Task BranchOfAnotherBusiness_IsNotFound_AsOneThatNeverWas()
    {
        using var owner = app.Owner(await app.NewTenantAsync());
        var branch = await owner.NewAsync();
        using var other = app.Owner(await app.NewTenantAsync());

        using var read = await other.GetAsync(BranchSteps.At($"branches/{branch.Id()}"));
        using var edited = await other.EditAsync(branch, new { name = "Mía" });
        using var deleted = await other.ChangeAsync(HttpMethod.Delete, branch);
        using var never = await other.GetAsync(BranchSteps.At($"branches/{Guid.CreateVersion7()}"));

        foreach (var answer in new[] { read, edited, deleted, never })
            await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.NotFound);

        await Assert.That((await other.JsonAsync("branches")).GetProperty("items").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    [Arguments("branches")]
    [Arguments("schedules")]
    [Arguments("day_rules")]
    [Arguments("rosters")]
    public async Task RowsOfOneBusiness_AreInvisibleToAnother_AndToNone(string table)
    {
        var business = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await client.NewAsync();
        var count = $"SELECT count(*) FROM branches.{table}";

        await Assert.That(await app.ScalarAsRuntimeAsync<long>(business, count)).IsEqualTo(1);
        await Assert.That(await app.ScalarAsRuntimeAsync<long>(other, count)).IsEqualTo(0);
        await Assert.That(await app.ScalarAsRuntimeAsync<long>(tenant: null, count)).IsEqualTo(0);
    }
}
