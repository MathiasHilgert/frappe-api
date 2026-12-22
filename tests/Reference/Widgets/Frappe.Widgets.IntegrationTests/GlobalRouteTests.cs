using System.Net;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A route of no business: anyone reads it, in their language, and it runs in no tenant.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(nameof(MigratorTests))]
public sealed class GlobalRouteTests(WidgetsApp app)
{
    private static readonly Uri Route = new("v1/materials", UriKind.Relative);

    [Test]
    public async Task GlobalRoute_AnswersTheSame_WithoutASession_AndToAnyOne()
    {
        var tenant = await app.NewTenantAsync();
        using var anonymous = app.Http();
        using var stranger = app.Http(new TestSession());
        using var pinned = app.Http(new TestSession { Pinned = tenant });

        await Assert.That(await CodesAsync(anonymous)).IsEqualTo("glass,oak,steel");
        await Assert.That(await CodesAsync(stranger)).IsEqualTo("glass,oak,steel");
        await Assert.That(await CodesAsync(pinned)).IsEqualTo("glass,oak,steel");
    }

    [Test]
    [Arguments("es", "es", "Acero")]
    [Arguments("es-AR", "es-AR", "Acero")]
    [Arguments("es-CO", "es", "Acero")]
    [Arguments("en", "en", "Steel")]
    [Arguments(null, "en", "Steel")]
    public async Task GlobalRoute_SpeaksTheLanguageOfTheRequest(string? accepted, string language, string name)
    {
        using var client = app.Http();
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri("v1/materials?page=3&pageSize=1", UriKind.Relative)
        );
        if (accepted is not null)
            request.Headers.Add("Accept-Language", accepted);

        using var response = await client.SendAsync(request);

        var page = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(response.Content.Headers.ContentLanguage).IsEquivalentTo([language]);
        await Assert.That(page.GetProperty("items")[0].GetProperty("name").GetString()).IsEqualTo(name);
    }

    [Test]
    public async Task GlobalRoute_RunsInNoTenant_EvenForASessionPinnedToOne()
    {
        var tenant = await app.NewTenantAsync();
        var subject = $"user-{Guid.NewGuid():N}";
        using var pinned = app.Http(new TestSession { Subject = subject, Pinned = tenant });

        using var response = await pinned.GetAsync(Route);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(app.MaterialReads.TryGet(subject, out var ranIn)).IsTrue();
        await Assert.That(ranIn).IsNull();
    }

    [Test]
    public async Task GlobalRoute_WithACredentialNobodyAccepts_Answers401()
    {
        using var client = app.Http();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "not-a-token");

        using var response = await client.GetAsync(Route);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task GlobalRoute_DoesNotExistBelowABusiness()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        using var response = await client.GetAsync(new Uri("materials", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task RouteOfABusiness_IsNotServedWithoutOne()
    {
        using var client = app.Http(new TestSession { Permissions = WidgetsClient.Permissions });

        using var response = await client.GetAsync(new Uri("v1/widgets", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private static async Task<string> CodesAsync(HttpClient client)
    {
        var page = await client.GetFromJsonAsync<JsonElement>(Route);
        return string.Join(
            ',',
            page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("code").GetString())
        );
    }
}
