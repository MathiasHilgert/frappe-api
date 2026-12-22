namespace Frappe.Identity.IntegrationTests;

[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class SchemaTests(IdentityApp app)
{
    [Test]
    public async Task Schema_IsMigrated_AndTheRuntimeRoleReachesIt()
    {
        var tenant = await app.NewTenantAsync();

        var waiting = await app.ScalarAsRuntimeAsync<long>(
            tenant,
            "SELECT count(*) FROM identity.outbox_messages WHERE tenant_id = current_setting('app.tenant_id')::uuid"
        );

        await Assert.That(waiting).IsEqualTo(0);
    }
}
