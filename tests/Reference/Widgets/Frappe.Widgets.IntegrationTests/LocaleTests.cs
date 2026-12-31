using System.Net;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class LocaleTests(WidgetsApp app)
{
    [Test]
    [Arguments("es", "es", "No se encontró el widget")]
    [Arguments("es-AR", "es-AR", "No se encontró el widget")]
    [Arguments("es-CO", "es", "No se encontró el widget")]
    [Arguments("fr, es;q=0.5, en;q=0.8", "en", "The widget was not found")]
    [Arguments("fr", "en", "The widget was not found")]
    [Arguments("es;q=0, en", "en", "The widget was not found")]
    [Arguments("*", "en", "The widget was not found")]
    [Arguments("not a language!", "en", "The widget was not found")]
    public async Task Error_IsTitledInTheBestSupportedLanguage(string accepted, string language, string title)
    {
        var tenant = await app.NewTenantAsync();

        using var response = await MissingWidgetAsync(tenant, accepted);
        using var problem = await ReadAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(response.Content.Headers.ContentLanguage).IsEquivalentTo([language]);
        await Assert.That(response.Headers.Vary).Contains("Accept-Language");
        await Assert.That(problem.RootElement.GetProperty("title").GetString()).IsEqualTo(title);
        // What a client and a developer read does not change with the language.
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo(WidgetErrors.NotFoundCode);
        await Assert.That(problem.RootElement.GetProperty("detail").GetString()).Contains("was not found");
    }

    /// <summary>
    /// Whoever fills in a form reads what is wrong next to each field, and not only that something is.
    /// </summary>
    [Test]
    [Arguments("es", "El nombre está vacío", "No se pudo leer un dato")]
    [Arguments("en", "The name is blank", "A field could not be read")]
    public async Task EachFieldThatIsWrong_IsTitledToo(string accepted, string blank, string unread)
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(accepted);

        var parts = new[] { new { name = "Bolt", quantity = 1 } };
        using var named = await client.PostOnceAsync("widgets", new { name = " ", parts });
        using var typed = await client.PostOnceAsync("widgets", new { name = 7, parts });

        await Assert.That(await FirstAsync(named)).IsEqualTo(blank);
        await Assert.That(await FirstAsync(typed)).IsEqualTo(unread);

        static async Task<string?> FirstAsync(HttpResponseMessage response)
        {
            using var problem = await ReadAsync(response);
            return problem.RootElement.GetProperty("errors")[0].GetProperty("title").GetString();
        }
    }

    [Test]
    public async Task CallerThatNamesNoLanguage_GetsTheTenantsDefault_AndOneThatDoesGetsItsOwn()
    {
        var tenant = await app.NewTenantAsync(locale: "es-AR");

        using var silent = await MissingWidgetAsync(tenant, accepted: null);
        using var english = await MissingWidgetAsync(tenant, "en-GB");

        await Assert.That(silent.Content.Headers.ContentLanguage).IsEquivalentTo(["es-AR"]);
        await Assert.That(english.Content.Headers.ContentLanguage).IsEquivalentTo(["en"]);
    }

    /// <summary>A business writes in more languages than the system speaks, and an error says the one it is in.</summary>
    [Test]
    [Arguments("fr", "en", "The widget was not found")]
    [Arguments("es-CL", "es", "No se encontró el widget")]
    public async Task TenantOfALanguageTheSystemDoesNotSpeak_IsToldItsErrorsInTheClosestOne(
        string locale,
        string spoken,
        string title
    )
    {
        var tenant = await app.NewTenantAsync(locale: locale);

        using var response = await MissingWidgetAsync(tenant, accepted: null);
        using var problem = await ReadAsync(response);

        await Assert.That(response.Content.Headers.ContentLanguage).IsEquivalentTo([spoken]);
        await Assert.That(problem.RootElement.GetProperty("title").GetString()).IsEqualTo(title);
    }

    /// <summary>Its language would tell somebody else that the tenant exists.</summary>
    [Test]
    [Arguments(true, HttpStatusCode.NotFound)]
    [Arguments(false, HttpStatusCode.Unauthorized)]
    public async Task CallerOutsideTheTenant_IsNotAnsweredInItsLanguage(bool hasSession, HttpStatusCode refused)
    {
        var tenant = await app.NewTenantAsync(locale: "es");
        using var stranger = app.Http(hasSession ? new TestSession { Memberships = [] } : null, tenant);

        using var response = await stranger.GetAsync(new Uri("widgets", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(refused);
        await Assert.That(response.Content.Headers.ContentLanguage).IsEquivalentTo(["en"]);
    }

    [Test]
    public async Task Message_CarriesTheLanguageOfTheRequestThatCausedIt()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        client.DefaultRequestHeaders.Add("Accept-Language", "es-AR");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());

        using var response = await client.PostAsJsonAsync(
            new Uri("widgets", UriKind.Relative),
            new { name = "Sprocket", parts = new[] { new { name = "Bolt", quantity = 1 } } }
        );
        response.EnsureSuccessStatusCode();

        var carried = await app.ScalarAsOwnerAsync<string>(
            $"SELECT string_agg(DISTINCT locale, ',') FROM widgets.outbox_messages WHERE tenant_id = '{tenant}'"
        );
        await Assert.That(carried).IsEqualTo("es-AR");
    }

    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    private async Task<HttpResponseMessage> MissingWidgetAsync(TenantId tenant, string? accepted)
    {
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        if (accepted is not null)
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", accepted);

        return await client.GetAsync(new Uri($"widgets/{Guid.CreateVersion7()}", UriKind.Relative));
    }
}
