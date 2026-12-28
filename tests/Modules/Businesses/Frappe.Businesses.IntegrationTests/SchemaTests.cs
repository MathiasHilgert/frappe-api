namespace Frappe.Businesses.IntegrationTests;

[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class SchemaTests(BusinessesApp app)
{
    [Test]
    public async Task Schema_IsMigrated_AndTheRuntimeRoleReachesIt()
    {
        var tenant = await app.NewTenantAsync();

        var waiting = await app.ScalarAsRuntimeAsync<long>(
            tenant,
            "SELECT count(*) FROM businesses.outbox_messages WHERE tenant_id = current_setting('app.tenant_id')::uuid"
        );

        await Assert.That(waiting).IsEqualTo(0);
    }
}
