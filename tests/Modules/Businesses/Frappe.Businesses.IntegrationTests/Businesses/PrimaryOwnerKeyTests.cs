using Npgsql;

namespace Frappe.Businesses.IntegrationTests.Businesses;

/// <summary>
/// The primary owner is always one of the owners, whatever the code does: PostgreSQL asks when the transaction ends, so
/// the two rows that point at each other are written in any order.
/// </summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class PrimaryOwnerKeyTests(BusinessesApp app)
{
    private const string Key = "fk_businesses_owners_primary_owner";

    [Test]
    public async Task BusinessWhosePrimaryOwnerIsNoOwner_IsNotSaved()
    {
        var (business, person) = (Guid.CreateVersion7(), Guid.CreateVersion7());

        var refused = await Assert
            .That(() => app.ExecuteAsOwnerAsync($"BEGIN; {Business(business, person)} COMMIT;"))
            .Throws<PostgresException>();

        await Assert.That(refused!.ConstraintName).IsEqualTo(Key);
        await Assert.That(await RowsAsync("businesses", $"id = '{business}'")).IsEqualTo(0);
    }

    [Test]
    public async Task PrimaryOwner_CannotStopBeingAnOwner_UntilThereIsAnother()
    {
        var (business, first, second) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        await app.ExecuteAsOwnerAsync(
            $"BEGIN; {Business(business, first)} {Owner(business, first)} {Owner(business, second)} COMMIT;"
        );
        var gone = $"DELETE FROM businesses.owners WHERE business_id = '{business}' AND person_id = '{first}';";

        var refused = await Assert.That(() => app.ExecuteAsOwnerAsync(gone)).Throws<PostgresException>();
        await app.ExecuteAsOwnerAsync(
            $"BEGIN; {gone} UPDATE businesses.businesses SET primary_owner_id = '{second}' WHERE id = '{business}'; COMMIT;"
        );

        await Assert.That(refused!.ConstraintName).IsEqualTo(Key);
        await Assert.That(await RowsAsync("owners", $"business_id = '{business}'")).IsEqualTo(1);
    }

    private static string Business(Guid id, Guid primaryOwner) => $"""
        INSERT INTO businesses.businesses
            (id, primary_owner_id, created_at, created_by, modified_at, modified_by, version)
        VALUES ('{id}', '{primaryOwner}', now(), 'test', now(), 'test', 1);
        """;

    private static string Owner(Guid business, Guid person) =>
        $"INSERT INTO businesses.owners (business_id, person_id, since) VALUES ('{business}', '{person}', now());";

    private Task<long> RowsAsync(string table, string where) =>
        app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM businesses.{table} WHERE {where}");
}
