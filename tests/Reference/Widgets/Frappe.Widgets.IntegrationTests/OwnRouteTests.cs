using System.Net;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Http;
using Frappe.Widgets.Application.Technicians.NameBackup;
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
    public async Task OwnRoute_WithASessionOfNoAccount_Answers401()
    {
        using var alice = app.Http(new TestSession { Subject = "alice" });

        using var response = await alice.GetAsync(Own);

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
    [Arguments("es-AR", "Cubrís a un técnico", "Cubrís a ", "Te eligió como reemplazo")]
    [Arguments("es-CO", "Cubres a un técnico", "Cubres a ", "Te eligió como reemplazo")]
    [Arguments("en", "You cover for a technician", "You cover for ", "They named you as their backup")]
    public async Task DelicateChange_WithAFreshProof_IsDone_AndItsMail_OfNoBusiness_SpeaksTheLanguageOfThePerson(
        string language,
        string subject,
        string title,
        string body
    )
    {
        var (client, email) = await EnrollAsync(
            new TestSession { ProvenAt = TimeProvider.System.GetUtcNow() },
            language
        );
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
        var mail = (await app.Mailbox.ReadAsync(backup))[0];
        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).StartsWith(title + email).And.Contains(body);
        await Assert.That(mail.Html).Contains(title + email).And.Contains(body).And.Contains("font-size: 24px\">");
        await Assert.That(mail.Images).IsEquivalentTo(["wrench"]);
    }

    [Test]
    public async Task GlobalMessage_SentByWorkOfATenant_IsRefused_AndLeavesFromWorkOfNone()
    {
        var ofATenant = app.WidgetsClientFor(await app.NewTenantAsync());

        var refused = async () => await SendAsync(ofATenant);

        var failure = await Assert.That(refused).Throws<InvalidOperationException>();
        await Assert.That(failure!.Message).Contains("work of a tenant");
        await Assert.That((await SendAsync(app.SystemInNoTenant())).Status).IsEqualTo(TriggerStatus.Succeeded);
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

    [Test]
    public async Task EnrolmentsOfOnePerson_AtTheSameTime_LeaveOne_AndTheRestAreTold()
    {
        for (var round = 0; round < 10; round++)
        {
            var session = new TestSession { Subject = Guid.CreateVersion7().ToString("D") };
            using var client = app.Http(session);
            using var gate = new SemaphoreSlim(0);
            var attempts = Enumerable
                .Range(0, 4)
                .Select(async _ =>
                {
                    await gate.WaitAsync();
                    using var response = await client.PostAsJsonAsync(Technicians, new { email = NewEmail() });
                    return response.StatusCode;
                })
                .ToList();
            gate.Release(attempts.Count);

            var answers = await Task.WhenAll(attempts);

            await Assert.That(answers.Count(status => status == HttpStatusCode.NoContent)).IsEqualTo(1);
            await Assert.That(answers.Count(status => status == HttpStatusCode.Conflict)).IsEqualTo(3);
        }
    }

    private static ValueTask<TriggerOutcome<Result>> SendAsync(FrappeClient client) =>
        client.ChangeAsync(
            (services, _) =>
            {
                services
                    .GetRequiredService<IMessageSender>()
                    .Send(new BackupNamedNotification(Guid.CreateVersion7(), Guid.CreateVersion7()));
                return ValueTask.FromResult(Result.Success);
            }
        );

    private static string NewEmail() => $"{Guid.NewGuid():N}@frappe.test";

    private static async Task<string?> EmailAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>(Own)).GetProperty("email").GetString();

    private async Task<(HttpClient Client, string Email)> EnrollAsync(
        TestSession? session = null,
        string language = "en"
    )
    {
        var client = app.Http((session ?? new TestSession()) with { Subject = Guid.CreateVersion7().ToString("D") });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        var email = NewEmail();
        using var response = await client.PostAsJsonAsync(Technicians, new { email });
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        return (client, email);
    }
}
