using System.Security.Cryptography;

namespace Frappe.Widgets.IntegrationTests;

[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class PersonalDataTests(WidgetsApp app)
{
    private const string Address = "ada@example.com";

    private static readonly ContactEmail Contact = ContactEmail.Create(Address).Value;

    [Test]
    public async Task PersonalValue_IsStoredEncryptedAndLoadsBackAsItWas()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();

        await client.ChangeWidgetAsync(id, widget => widget.AssignContact(Contact));

        var stored = await StoredContactAsync(tenant, id);
        string? loaded = null;
        await client.ChangeWidgetAsync(id, widget =>
        {
            loaded = widget.Contact?.Value;
            return Result.Success;
        });
        await Assert.That(stored).StartsWith("k1:");
        await Assert.That(stored).DoesNotContain("ada");
        await Assert.That(loaded).IsEqualTo(Address);
    }

    [Test]
    public async Task UnchangedPersonalValue_IsNotEncryptedAgain()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        await client.ChangeWidgetAsync(id, widget => widget.AssignContact(Contact));
        var before = await StoredContactAsync(tenant, id);

        await client.ChangeWidgetAsync(id, widget =>
            widget.ChangePartQuantity(widget.Parts[0].Id, Quantity.Create(8).Value)
        );

        await Assert.That(await StoredContactAsync(tenant, id)).IsEqualTo(before);
    }

    [Test]
    public async Task PersonalValue_ThatIsTheOnlyChangeOfWhatWasLoaded_IsStored()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        await client.ChangeWidgetAsync(id, widget => widget.AssignContact(Contact));
        var before = await StoredContactAsync(tenant, id);

        var other = ContactEmail.Create("grace@example.com").Value;
        await client.ChangeWidgetAsync(id, widget => widget.AssignContact(other));

        await Assert.That(await StoredContactAsync(tenant, id)).IsNotEqualTo(before);
        await Assert.That(await FindAsync(client, other)).IsEqualTo(id);
        await Assert.That(await FindAsync(client, Contact)).IsNull();
    }

    [Test]
    public async Task EqualValues_InTwoRows_ProduceDifferentCiphertexts()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var first = await client.AssembleAsync("First");
        var second = await client.AssembleAsync("Second");

        await client.ChangeWidgetAsync(first, widget => widget.AssignContact(Contact));
        await client.ChangeWidgetAsync(second, widget => widget.AssignContact(Contact));

        await Assert
            .That(await StoredContactAsync(tenant, first))
            .IsNotEqualTo(await StoredContactAsync(tenant, second));
    }

    [Test]
    public async Task Ciphertext_CopiedToAnotherRow_DoesNotDecrypt()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var source = await client.AssembleAsync("Source");
        var target = await client.AssembleAsync("Target");
        await client.ChangeWidgetAsync(source, widget => widget.AssignContact(Contact));

        await app.ExecuteAsOwnerAsync(
            $"UPDATE widgets.widgets SET contact = (SELECT contact FROM widgets.widgets WHERE id = '{source.Value:D}') WHERE id = '{target.Value:D}'"
        );
        var act = async () => await client.ChangeWidgetAsync(target, _ => Result.Success);

        await Assert.That(act).Throws<AuthenticationTagMismatchException>();
    }

    [Test]
    public async Task ExactMatchLookup_FindsTheRowWithoutDecryptingAndOnlyInItsTenant()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var other = app.WidgetsClientFor(await app.NewTenantAsync());
        var id = await client.AssembleAsync();
        var otherId = await other.AssembleAsync();
        await client.ChangeWidgetAsync(id, widget => widget.AssignContact(Contact));
        await other.ChangeWidgetAsync(otherId, widget => widget.AssignContact(Contact));

        var found = await FindAsync(client, Contact);
        var missing = await FindAsync(client, ContactEmail.Create("nobody@example.com").Value);
        var hashes = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(DISTINCT contact_lookup) FROM widgets.widgets WHERE id IN ('{id.Value:D}', '{otherId.Value:D}')"
        );

        await Assert.That(found).IsEqualTo(id);
        await Assert.That(missing).IsNull();
        await Assert.That(hashes).IsEqualTo(2);
    }

    private static async Task<WidgetId?> FindAsync(FrappeClient client, ContactEmail contact)
    {
        WidgetId? found = null;
        await client.ChangeAsync(
            async (services, token) =>
            {
                found = (await services.GetRequiredService<IWidgetRepository>().FindByContactAsync(contact, token))?.Id;
                return Result.Success;
            }
        );
        return found;
    }

    private Task<string?> StoredContactAsync(TenantId tenant, WidgetId id) =>
        app.ScalarAsRuntimeAsync<string>(tenant, $"SELECT contact FROM widgets.widgets WHERE id = '{id.Value:D}'");
}
