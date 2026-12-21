using System.Net;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Http;
using Frappe.Widgets.Domain.Technicians;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>What is the caller's own, on a route of no business: it is of whoever signed in, and nobody else's.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class OwnRouteTests(WidgetsApp app)
{
    private static readonly Uri Technicians = new("v1/technicians", UriKind.Relative);
    private static readonly Uri Own = new("v1/technicians/me", UriKind.Relative);
    private static readonly Uri Backup = new("v1/technicians/me/backup", UriKind.Relative);

    [Test]
    public async Task OwnRoute_WithNoSession_Answers401()
    {
        using var anonymous = app.Http();

        using var response = await anonymous.GetAsync(Own);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task OwnRoute_AnswersEachPersonWithTheirOwn_AndNeedsNoPermission()
    {
        var (ana, anasEmail) = await EnrollAsync();
        var (leo, leosEmail) = await EnrollAsync();
        using (ana)
        using (leo)
        {
            await Assert.That(await EmailAsync(ana)).IsEqualTo(anasEmail);
            await Assert.That(await EmailAsync(leo)).IsEqualTo(leosEmail);
        }
    }

    [Test]
    public async Task OwnRoute_ServesASessionPinnedToABusinessToo()
    {
        var pinned = await app.NewTenantAsync();
        var (client, email) = await EnrollAsync(new TestSession { Pinned = pinned });
        using (client)
            await Assert.That(await EmailAsync(client)).IsEqualTo(email);
    }

    [Test]
    public async Task DelicateChange_WithAnOldProof_Answers403_WithACodeOfItsOwn_AndChangesNothing()
    {
        var old = TimeProvider.System.GetUtcNow() - StepUpAttribute.Window;
        foreach (var provenAt in new DateTimeOffset?[] { null, old })
        {
            var (client, _) = await EnrollAsync(new TestSession { ProvenAt = provenAt });
            using (client)
            {
                using var response = await client.PutAsJsonAsync(Backup, new { email = NewEmail() });

                var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
                await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
                await Assert
                    .That(problem.GetProperty("code").GetString())
                    .IsEqualTo(ErrorProblems.ReauthenticationRequiredCode);
                var own = await client.GetFromJsonAsync<JsonElement>(Own);
                await Assert.That(own.GetProperty("backup").ValueKind).IsEqualTo(JsonValueKind.Null);
            }
        }
    }

    [Test]
    public async Task DelicateChange_WithAFreshProof_IsDone_AndItsMailBelongsToNoBusiness()
    {
        var (client, _) = await EnrollAsync(new TestSession { ProvenAt = TimeProvider.System.GetUtcNow() });
        var backup = NewEmail();
        using (client)
        {
            using var response = await client.PutAsJsonAsync(Backup, new { email = backup });
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        }

        await FrappeApp.WaitUntilAsync(
            async () => (await app.Mailbox.ReadAsync(backup)).Count == 1,
            "the backup is told"
        );
        await Assert.That((await app.Mailbox.ReadAsync(backup))[0].Subject).IsEqualTo("You cover for a technician");
    }

    [Test]
    public async Task SecondEnrolment_OfOnePerson_IsRefused()
    {
        var (client, _) = await EnrollAsync();
        using (client)
        {
            using var again = await client.PostAsJsonAsync(Technicians, new { email = NewEmail() });

            var problem = await again.Content.ReadFromJsonAsync<JsonElement>();
            await Assert.That(problem.GetProperty("code").GetString()).IsEqualTo(TechnicianErrors.AlreadyEnrolledCode);
        }
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@frappe.test";

    private static async Task<string?> EmailAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>(Own)).GetProperty("email").GetString();

    private async Task<(HttpClient Client, string Email)> EnrollAsync(TestSession? session = null)
    {
        var client = app.Http((session ?? new TestSession()) with { Subject = Guid.CreateVersion7().ToString("D") });
        var email = NewEmail();
        using var response = await client.PostAsJsonAsync(Technicians, new { email });
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        return (client, email);
    }
}
