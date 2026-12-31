using System.Globalization;
using System.Text.Json;
using Frappe.Branches.IntegrationTests.Stops;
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

    /// <summary>The same day again is no news. When it ends they are told apart: that is of the job.</summary>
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
        var own = (await app.Mailbox.ReadAsync(martin.Email)).Single();
        await Assert
            .That(told.Text)
            .Contains("Martín Gómez chose that day as the last one.")
            .And.Contains("that day can be changed or taken back until it ends");
        await Assert
            .That(own.Text)
            .Contains("Podés cambiar ese día, o sacarlo, hasta que termine.")
            .And.DoesNotContain("reabrirla");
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

        var own = await MailAsync(martin.Email, "Palermo cambió de dirección");
        await Assert.That(own.Text).Contains("ahí van a ir tus clientes");
        var told = await MailAsync(juana.Email, "Palermo has another address");
        await Assert.That($"{told.Text}{told.Html}").DoesNotContain("Gorriti").And.DoesNotContain("4900");
        await Assert.That(await SentAsync(branch, "branch_moved")).IsEqualTo(2);
    }

    /// <summary>
    /// The pin was a little off: with the same address it is the same place, and nobody goes anywhere else.
    /// </summary>
    [Test]
    public async Task PointThatIsCorrected_IsToldToNobody()
    {
        var (_, client, branch, _, _) = await OpenAsync();
        using var _ = client;
        using var moved = await client.ActAsync(HttpMethod.Post, branch, "relocation", At(-34.5836));
        moved.EnsureSuccessStatusCode();
        var before = await SentAsync(branch, "branch_moved");

        using var said = await client.ActAsync(HttpMethod.Post, await ReadAsync(), "relocation", At(-34.5845));
        said.EnsureSuccessStatusCode();
        using var edited = await client.EditAsync(
            await ReadAsync(),
            new { point = new { latitude = -34.585, longitude = -58.4327 } }
        );
        edited.EnsureSuccessStatusCode();

        await Assert.That((before, await SentAsync(branch, "branch_moved"))).IsEqualTo((2, 2));
        await Assert
            .That((await ReadAsync()).GetProperty("address").GetProperty("point").GetProperty("latitude").GetDouble())
            .IsEqualTo(-34.585);

        async Task<JsonElement> ReadAsync() => await client.JsonAsync($"branches/{branch.Id()}");

        static object At(double latitude) =>
            new
            {
                locality = BranchSteps.BuenosAires,
                street = "Honduras",
                number = "5500",
                point = new { latitude, longitude = -58.4327 },
                foundBy = "search",
            };
    }

    /// <summary>Whoever was told that it closes is told that it does not.</summary>
    [Test]
    public async Task LastDayThatIsTakenBack_IsToldToo()
    {
        var (_, client, branch, martin, juana) = await OpenAsync();
        using var _ = client;
        var last = branch.Today().AddDays(20);
        using var set = await client.ActAsync(HttpMethod.Put, branch, "last-day", new { date = last, reason = "sold" });
        set.EnsureSuccessStatusCode();
        using var back = await client.ActAsync(
            HttpMethod.Delete,
            await client.JsonAsync($"branches/{branch.Id()}"),
            "last-day"
        );
        back.EnsureSuccessStatusCode();
        using var again = await client.ActAsync(
            HttpMethod.Delete,
            await client.JsonAsync($"branches/{branch.Id()}"),
            "last-day"
        );
        again.EnsureSuccessStatusCode();

        var own = await MailAsync(
            martin.Email,
            $"Palermo ya no cierra el {last.ToString("M", new CultureInfo("es-AR"))} de {last.Year}"
        );
        var told = await MailAsync(
            juana.Email,
            $"Palermo no longer closes on {last.ToString("M", new CultureInfo("en"))}, {last.Year}"
        );
        await Assert.That(own.Text).Contains("Sacaste ese día como el último.");
        await Assert.That(told.Text).Contains("Martín Gómez took that day back.");
        await Assert.That(await SentAsync(branch, "last_day_taken_back")).IsEqualTo(2);
    }

    /// <summary>Nobody was told where one in preparation is, so nobody is told that it is somewhere else.</summary>
    [Test]
    public async Task ConversionOfABranchInPreparation_IsToldToNobody()
    {
        var (_, client, branch, _, _) = await OpenAsync();
        using var _ = client;
        var truck = await client.NewAsync("Camión", "food_truck");
        var body = JsonSerializer
            .SerializeToNode(
                new
                {
                    type = "dining_room",
                    address = Place("Gorriti", "4900"),
                    hours = BranchSteps.Palermo(),
                },
                JsonSerializerOptions.Web
            )!
            .AsObject();
        body["expectedScheduleVersion"] = truck.GetProperty("schedule").GetProperty("version").GetInt64();

        using var settled = await client.ActAsync(HttpMethod.Post, truck, "conversion", body);

        await Assert.That(await settled.ProblemAsync()).IsEqualTo(string.Empty);
        await Assert.That(await SentAsync(branch, "branch_moved")).IsEqualTo(0);
    }

    /// <summary>A food truck that settles somewhere has another address, as one that moves.</summary>
    [Test]
    public async Task ConversionThatEndsSomewhere_IsToldAsAMove()
    {
        var (_, client, branch, _, juana) = await OpenAsync();
        using var _ = client;
        using var gone = await ConvertAsync(
            branch,
            new
            {
                type = "food_truck",
                stop = StopSteps.Once(branch.Today().AddDays(3)),
                confirms = true,
            }
        );
        gone.EnsureSuccessStatusCode();
        var before = await SentAsync(branch, "branch_moved");
        using var back = await ConvertAsync(
            await client.JsonAsync($"branches/{branch.Id()}"),
            new
            {
                type = "dining_room",
                address = Place("Gorriti", "4900"),
                hours = BranchSteps.Palermo(),
                confirms = true,
            }
        );
        back.EnsureSuccessStatusCode();

        var told = await MailAsync(juana.Email, "Palermo has another address");
        await Assert.That(before).IsEqualTo(0);
        await Assert.That(told.Text).Contains("only its owners see it").And.DoesNotContain("Gorriti");

        async Task<HttpResponseMessage> ConvertAsync(JsonElement of, object body)
        {
            var sent = JsonSerializer.SerializeToNode(body, JsonSerializerOptions.Web)!.AsObject();
            sent["expectedScheduleVersion"] = of.GetProperty("schedule").GetProperty("version").GetInt64();
            return await client.ActAsync(HttpMethod.Post, of, "conversion", sent);
        }
    }

    /// <summary>Nobody goes to a place that is not shown: it may be the home of whoever cooks.</summary>
    [Test]
    public async Task MoveOfABranchWithAHiddenAddress_SendsNobodyThere()
    {
        var (_, client, branch, martin, juana) = await OpenAsync();
        using var _ = client;
        using var hidden = await client.ActAsync(HttpMethod.Delete, branch, "address-publication");
        hidden.EnsureSuccessStatusCode();

        using var moved = await client.ActAsync(
            HttpMethod.Post,
            await client.JsonAsync($"branches/{branch.Id()}"),
            "relocation",
            Place("Gorriti", "4900")
        );
        moved.EnsureSuccessStatusCode();

        var own = await MailAsync(martin.Email, "Palermo cambió de dirección");
        var told = await MailAsync(juana.Email, "Palermo has another address");
        await Assert.That(own.Text).Contains("solo la ven los dueños").And.DoesNotContain("clientes");
        await Assert.That(told.Text).Contains("only its owners see it").And.DoesNotContain("customers");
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
