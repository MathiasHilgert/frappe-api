using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Media.Infrastructure.Store;
using Frappe.Media.Infrastructure.Worker;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Microsoft.Extensions.Options;

namespace Frappe.Media.IntegrationTests.Worker;

/// <summary>How the Worker is asked, and what is made of an answer nobody expected: it is asked again.</summary>
[ClassDataSource<MediaApp>(Shared = SharedType.PerTestSession), ExternalEffect]
public sealed class WorkerPicturePreparerTests(MediaApp app)
{
    [Test]
    [Arguments(HttpStatusCode.ServiceUnavailable)]
    [Arguments(HttpStatusCode.Unauthorized)]
    [Arguments(HttpStatusCode.BadRequest)]
    [Arguments(HttpStatusCode.NoContent)]
    [Arguments(HttpStatusCode.Redirect)]
    public async Task AnyOtherAnswer_IsNoAnswer(HttpStatusCode status)
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        app.Worker.Down(picture, status);

        var prepared = await PrepareAsync(tenant, picture);

        await Assert.That(prepared).IsNull();
        await Assert.That(app.Worker.AskedOf(picture)).IsEqualTo(1);
    }

    [Test]
    public async Task PictureAskedForTwice_IsPreparedTheSame()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);

        var first = await PrepareAsync(tenant, picture);
        var second = await PrepareAsync(tenant, picture);

        await Assert.That(first).IsEqualTo(Preparation.Ready("YSBjdXAgb2YgY29mZmVlIGF0IDEyOA=="));
        await Assert.That(second).IsEqualTo(first);
    }

    [Test]
    [Arguments("https://pictures.example.com/", true)]
    [Arguments("http://pictures:8787/", true)]
    [Arguments("http://localhost:8787/", true)]
    [Arguments("http://pictures.example.com/", false)]
    [Arguments("http://[2001:db8::1]/", false)]
    [Arguments("http://203.0.113.9/", false)]
    [Arguments("ftp://pictures/", false)]
    public async Task Secret_NeverTravelsInTheClear(string address, bool isTaken)
    {
        WorkerOptions options = new() { BaseAddress = new(address), Secret = PictureWorker.Secret };

        var result = new WorkerOptionsValidator().Validate(Options.DefaultName, options);

        await Assert.That(result.Succeeded).IsEqualTo(isTaken);
    }

    [Test]
    [Arguments("")]
    [Arguments("short")]
    [Arguments("a secret with spaces in it")]
    [Arguments("a-secret-that-ends-in-a-line\n")]
    public async Task SecretThatIsNone_StopsTheStart(string secret)
    {
        WorkerOptions options = new() { BaseAddress = new(PictureWorker.Address), Secret = secret };

        await Assert.That(new WorkerOptionsValidator().Validate(Options.DefaultName, options).Failed).IsTrue();
    }

    private async Task<Preparation?> PrepareAsync(TenantId tenant, Guid picture)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var clients = scope.ServiceProvider.GetRequiredService<IHttpClientFactory>();
        using var client = clients.CreateClient(nameof(IPicturePreparer));
        PictureKeys keys = new(
            new TestPrincipal(PrincipalKind.System, "test", tenant, new HashSet<string>(StringComparer.Ordinal))
        );
        var preparer = ActivatorUtilities.CreateInstance<WorkerPicturePreparer>(scope.ServiceProvider, client, keys);
        return await preparer.PrepareAsync(new PictureId(picture), wantsInline: true, CancellationToken.None);
    }
}
