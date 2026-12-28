using System.Net;
using System.Text.Json;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.IntegrationTests.Profiles;

/// <summary>The logo, from the file that somebody uploads to the mails and the lists that show it.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class LogoTests(BusinessesApp app)
{
    [Test]
    public async Task Logo_IsSeenByAnybody_InTheListsAndInTheMails()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        using var client = app.Proven(juana);
        var ana = app.People.Register("Ana", "Ruiz");

        var logo = await app.LogoAsync(client, business);
        var invitation = await app.InvitedAsync(juana, business, ana.Email);
        var mail = await app.MailAsync(ana.Email, "Juana Pérez te invitó a La Esquina");
        using var invited = app.Person(ana);
        using var found = await invited.UseLinkAsync(OwnerSteps.TokenOf(mail), "lookup");

        var small = logo.GetProperty("smallUrl").GetString();
        await Assert.That(await SeeAsync(logo, "largeUrl")).IsEqualTo((HttpStatusCode.OK, "a corner at 512"));
        await Assert.That(await SeeAsync(logo, "smallUrl")).IsEqualTo((HttpStatusCode.OK, "a corner at 128"));
        await Assert.That(await ListedAsync(client, "v1/businesses")).IsEqualTo(small);
        var waiting = (await invited.JsonAsync("v1/me/owner-invitations")).GetProperty("items")[0];
        await Assert.That(waiting.GetProperty("id").GetGuid()).IsEqualTo(invitation);
        await Assert.That(waiting.GetProperty("business").GetProperty("logoUrl").GetString()).IsEqualTo(small);
        await Assert
            .That((await found.JsonAsync()).GetProperty("business").GetProperty("logoUrl").GetString())
            .IsEqualTo(small);
        await Assert.That(mail.Html).Contains("alt=\"La Esquina\"");
        await Assert.That(mail.Images).Count().IsEqualTo(1);
    }

    [Test]
    public async Task AnotherLogo_TakesItsPlace_AndTheOneBeforeIsStillSeenForAMonth()
    {
        var (client, business) = await OwnerAsync();
        using var _ = client;
        var first = await app.LogoAsync(client, business);

        var second = await app.LogoAsync(client, business, "a new sign");

        await Assert.That(await SeeAsync(second, "smallUrl")).IsEqualTo((HttpStatusCode.OK, "a new sign at 128"));
        await FrappeApp.WaitUntilAsync(
            async () => await StateAsync(first) is "retired",
            "Media learns that nobody uses the one before"
        );
        await Assert.That((await SeeAsync(first, "smallUrl")).Status).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await app.ScalarAsOwnerAsync<long>(Count(business, "a new sign at 128"))).IsEqualTo(1);
    }

    [Test]
    public async Task FileThatIsNoPicture_LeavesTheOneBefore_AndSaysWhy()
    {
        var (client, business) = await OwnerAsync();
        using var _ = client;
        var first = await app.LogoAsync(client, business);
        var wrong = await client.UploadAsync(business, "this is not a picture");

        await client.ChooseAsync(business, wrong);
        var refused = await client.LogoAsync(business, "refused");

        await Assert.That(refused.GetProperty("pictureId").GetGuid()).IsEqualTo(wrong);
        await Assert.That(refused.GetProperty("refusal").GetString()).IsEqualTo("notAPicture");
        await Assert
            .That(refused.GetProperty("smallUrl").GetString())
            .IsEqualTo(first.GetProperty("smallUrl").GetString());
    }

    /// <summary>Nobody is asked whether there is such a picture: it is answered as any other that will not be seen.</summary>
    [Test]
    public async Task PictureOfAnotherBusiness_IsMissing()
    {
        var (client, business) = await OwnerAsync();
        using var _ = client;
        var (other, another) = await OwnerAsync();
        using var __ = other;

        await client.ChooseAsync(business, await other.UploadAsync(another));
        var refused = await client.LogoAsync(business, "refused");

        await Assert.That(refused.GetProperty("refusal").GetString()).IsEqualTo("missing");
        await Assert.That(refused.GetProperty("smallUrl").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task NoLogo_TakesItAwayFromTheListsAndTheMails()
    {
        var (client, business) = await OwnerAsync();
        using var _ = client;
        await app.LogoAsync(client, business);

        await client.ChooseAsync(business, picture: null);

        await Assert.That((await client.LogoAsync(business)).ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(await ListedAsync(client, "v1/businesses")).IsNull();
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM businesses.mail_logos WHERE business_id = '{business}'"
                )
            )
            .IsEqualTo(0);
    }

    /// <summary>It is taken down at once, its mail still has it, and it comes back with the business.</summary>
    [Test]
    public async Task BusinessThatCloses_HidesItsLogo_AndShowsItWhenItOpensAgain()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        using var client = app.Proven(juana);
        var logo = await app.LogoAsync(client, business);

        using var closed = await client.CloseAsync(business);
        closed.EnsureSuccessStatusCode();
        await SeenAsync(logo, HttpStatusCode.NotFound);
        var hidden = await client.LogoAsync(business);
        var listed = await ListedAsync(client, "v1/businesses");
        var mail = await app.MailAsync(juana.Email, "La Esquina se cerró");
        using var reopened = await client.ReopenAsync(business);
        reopened.EnsureSuccessStatusCode();
        await SeenAsync(logo, HttpStatusCode.OK);

        await Assert.That(hidden.GetProperty("smallUrl").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(listed).IsNull();
        await Assert.That(mail.Html).Contains("alt=\"La Esquina\"");
        await Assert
            .That((await client.LogoAsync(business)).GetProperty("smallUrl").GetString())
            .IsEqualTo(logo.GetProperty("smallUrl").GetString());
    }

    /// <summary>What was asked for while it was open is there when it opens again, and nobody saw it meanwhile.</summary>
    [Test]
    public async Task LogoThatWasBeingPrepared_WhenTheBusinessClosed_IsThereWhenItOpensAgain()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id);
        using var client = app.Proven(juana);
        var picture = await client.UploadAsync(business);
        app.Pictures.Meanwhile(picture, async () =>
        {
            using var closed = await client.CloseAsync(business);
            closed.EnsureSuccessStatusCode();
        });

        await client.ChooseAsync(business, picture);
        var hidden = await client.LogoAsync(business, "ready");
        using var reopened = await client.ReopenAsync(business);
        reopened.EnsureSuccessStatusCode();
        var logo = await client.LogoAsync(business);
        await SeenAsync(logo, HttpStatusCode.OK);

        await Assert.That(hidden.GetProperty("smallUrl").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(logo.GetProperty("pictureId").GetGuid()).IsEqualTo(picture);
    }

    private static string Count(Guid business, string png) => $"""
        SELECT count(*) FROM businesses.mail_logos
        WHERE business_id = '{business}' AND tenant_id = '{business}' AND convert_from(png, 'UTF8') = '{png}'
        """;

    private static async Task<string?> ListedAsync(HttpClient client, string path) =>
        (await client.JsonAsync(path)).GetProperty("items")[0].GetProperty("logoUrl").GetString();

    private static async Task<(HttpStatusCode Status, string Body)> SeeAsync(JsonElement logo, string which)
    {
        using var seen = await Outside.GetAsync(new Uri(logo.GetProperty(which).GetString()!));
        return (seen.StatusCode, await seen.Content.ReadAsStringAsync());
    }

    private static Task SeenAsync(JsonElement logo, HttpStatusCode status) =>
        FrappeApp.WaitUntilAsync(
            async () => (await SeeAsync(logo, "smallUrl")).Status == status,
            $"the logo is answered with {status}",
            TimeSpan.FromSeconds(30)
        );

    private Task<string?> StateAsync(JsonElement logo) =>
        app.ScalarAsOwnerAsync<string>(
            $"SELECT state FROM media.pictures WHERE id = '{logo.GetProperty("pictureId").GetGuid()}'"
        );

    private async Task<(HttpClient Client, Guid Business)> OwnerAsync()
    {
        var person = Guid.CreateVersion7();
        return (app.Person(person), await app.NewBusinessAsync(person));
    }
}
