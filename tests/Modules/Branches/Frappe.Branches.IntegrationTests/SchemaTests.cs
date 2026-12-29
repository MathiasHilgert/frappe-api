namespace Frappe.Branches.IntegrationTests;

[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class SchemaTests(BranchesApp app)
{
    [Test]
    public async Task Schema_IsMigrated_AndTheRuntimeRoleReachesIt()
    {
        var tenant = await app.NewTenantAsync();

        var waiting = await app.ScalarAsRuntimeAsync<long>(
            tenant,
            "SELECT count(*) FROM branches.outbox_messages WHERE tenant_id = current_setting('app.tenant_id')::uuid"
        );

        await Assert.That(waiting).IsEqualTo(0);
    }
}
