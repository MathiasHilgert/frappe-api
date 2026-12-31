using System.Text.Json;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>What every owner is written about a branch, as it reaches their inbox.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class BranchMailTests(BranchesApp app)
{
    private static readonly object Sold = new { reason = "sold" };

    /// <summary>Each one in the language of their account, whoever did it too.</summary>
    [Test]
    public async Task ClosingForGood_IsToldToEveryOwner_InTheirLanguage_AndNeverWhy()
    {
        var (business, client, branch, martin, juana) = await OpenAsync();
        using var _ = client;

        using var closed = await client.ActAsync(HttpMethod.Post, branch, "closure", Sold);
        closed.EnsureSuccessStatusCode();
        var own = await MailAsync(martin.Email, "Palermo se cerró para siempre");
        var told = await MailAsync(juana.Email, "Palermo was closed for good");

        await Assert.That(own.Text).Contains("Cerraste esta sucursal de La Esquina.");
        await Assert
            .That(told.Text)
            .Contains("Martín Gómez closed this branch of La Esquina.")
            .And.Contains($"https://console.test/businesses/{business}/branches/{branch.Id()}")
            .And.DoesNotContain("sold");
    }

    /// <summary>The same day again is no news, and neither is the job that writes it down when it ends.</summary>
    [Test]
    public async Task LastDay_IsToldOnce_WhenSomebodyChoosesIt()
    {
        var (_, client, branch, martin, juana) = await OpenAsync();
        using var _ = client;
        var last = new { date = branch.Today().AddDays(20), reason = "sold" };

        using var set = await client.ActAsync(HttpMethod.Put, branch, "last-day", last);
        set.EnsureSuccessStatusCode();
        using var again = await client.ActAsync(
            HttpMethod.Put,
            await client.JsonAsync($"branches/{branch.Id()}"),
            "last-day",
            last
        );
        again.EnsureSuccessStatusCode();

        await FrappeApp.WaitUntilAsync(
            async () =>
                (await app.Mailbox.ReadAsync(juana.Email)).Count > 0
                && (await app.Mailbox.ReadAsync(martin.Email)).Count > 0,
            "both are told"
        );
        var told = (await app.Mailbox.ReadAsync(juana.Email)).Single();
        await Assert.That(told.Subject).StartsWith("Palermo closes on ");
        await Assert.That(told.Text).Contains("Martín Gómez chose that day as the last one.");
        await Assert.That(await SentAsync(branch, "branch_closed")).IsEqualTo(2);
    }

    /// <summary>Where it is may be a home: who reads the mail looks at it in the console.</summary>
    [Test]
    public async Task Move_IsToldWithoutTheAddress_AndTheSamePlaceAgainIsNot()
    {
        var (_, client, branch, martin, juana) = await OpenAsync();
        using var _ = client;

        using var moved = await client.ActAsync(HttpMethod.Post, branch, "relocation", Place("Gorriti", "4900"));
        moved.EnsureSuccessStatusCode();
        using var same = await client.ActAsync(
            HttpMethod.Post,
            await client.JsonAsync($"branches/{branch.Id()}"),
            "relocation",
            Place("Gorriti", "4900")
        );
        same.EnsureSuccessStatusCode();

        await MailAsync(martin.Email, "Palermo cambió de dirección");
        var told = await MailAsync(juana.Email, "Palermo has another address");
        await Assert.That($"{told.Text}{told.Html}").DoesNotContain("Gorriti").And.DoesNotContain("4900");
        await Assert.That(await SentAsync(branch, "branch_moved")).IsEqualTo(2);
    }

    private static object Place(string street, string number) =>
        new
        {
            locality = BranchSteps.BuenosAires,
            street,
            number,
            foundBy = "byHand",
        };

    private async Task<(
        TenantId Business,
        HttpClient Client,
        JsonElement Branch,
        IdentityPerson Martin,
        IdentityPerson Juana
    )> OpenAsync()
    {
        var business = await app.NewTenantAsync();
        var martin = app.People.Register("Martín", "Gómez", "es-AR");
        var juana = app.People.Register("Juana", "Pérez", "en");
        app.Businesses.Owned(business, martin.Id, juana.Id);
        var client = app.ProvenOwner(business, martin.Id);
        return (business, client, await client.WorkingAsync(), martin, juana);
    }

    private Task<long> SentAsync(JsonElement branch, string notification) =>
        app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM branches.outbox_messages AS sent JOIN branches.branches AS b USING (tenant_id) WHERE b.id = '{branch.Id()}' AND sent.subject LIKE '%{notification}%'"
        );

    private async Task<DeliveredEmail> MailAsync(string address, string subject)
    {
        DeliveredEmail? mail = null;
        await FrappeApp.WaitUntilAsync(
            async () =>
                (
                    mail = (await app.Mailbox.ReadAsync(address)).FirstOrDefault(one =>
                        string.Equals(one.Subject, subject, StringComparison.Ordinal)
                    )
                )
                    is not null,
            $"'{subject}' reaches {address}"
        );
        return mail!;
    }
}
