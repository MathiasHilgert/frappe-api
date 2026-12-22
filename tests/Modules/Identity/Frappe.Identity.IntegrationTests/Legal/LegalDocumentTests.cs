using System.Net;
using System.Text.Json;
using Frappe.Platform.Testing;
using Npgsql;

namespace Frappe.Identity.IntegrationTests.Legal;

/// <summary>What people accept: anyone reads it, in their language, and only whoever runs the platform publishes it.</summary>
[ClassDataSource<LegalApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(nameof(LegalApp))]
public sealed class LegalDocumentTests(LegalApp app)
{
    [Test]
    [Arguments("terms")]
    [Arguments("privacy")]
    public async Task EachDocument_ShipsWithAnExample_ThatSaysItIsOne(string document)
    {
        var spanish = await GetAsync($"v1/legal-documents/{document}/versions/0", "es-AR");
        var english = await GetAsync($"v1/legal-documents/{document}/versions/0", "fr");

        await Assert.That(spanish.GetProperty("document").GetString()).IsEqualTo(document);
        await Assert.That(spanish.GetProperty("locale").GetString()).IsEqualTo("es");
        await Assert.That(spanish.GetProperty("text").GetString()).Contains("Texto de ejemplo");
        await Assert.That(english.GetProperty("locale").GetString()).IsEqualTo("en");
        await Assert.That(english.GetProperty("text").GetString()).Contains("Example text");
    }

    [Test]
    public async Task PublishedVersion_IsTheOneInForce_AndTheOneBeforeIsStillRead()
    {
        var version = $"v-{Guid.NewGuid():N}"[..20];
        await PublishAsync("terms", version, "now()", """{"es-AR":"Las nuevas","en":"The new ones"}""");

        var current = await GetAsync("v1/legal-documents/terms", "es-AR");
        var before = await GetAsync("v1/legal-documents/terms/versions/0", "en");
        var all = await GetAsync("v1/legal-documents", "en");

        await Assert.That(current.GetProperty("version").GetString()).IsEqualTo(version);
        await Assert.That(current.GetProperty("text").GetString()).IsEqualTo("Las nuevas");
        await Assert.That(current.GetProperty("locale").GetString()).IsEqualTo("es-AR");
        await Assert.That(before.GetProperty("version").GetString()).IsEqualTo("0");
        await Assert
            .That(
                all.GetProperty("items")
                    .EnumerateArray()
                    .Select(one => $"{one.GetProperty("document")}:{one.GetProperty("version")}")
            )
            .IsEquivalentTo(["privacy:0", $"terms:{version}"]);
    }

    [Test]
    public async Task VersionOfTheFuture_IsSeenByNobody_UntilItsDay()
    {
        await PublishAsync("privacy", "3000-01", "now() + interval '1 day'", """{"en":"Not yet"}""");

        using var client = app.Http();
        using var named = await client.GetAsync(Uri("v1/legal-documents/privacy/versions/3000-01"));
        var current = await GetAsync("v1/legal-documents/privacy", "en");

        await Assert.That(named.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(current.GetProperty("version").GetString()).IsEqualTo("0");
    }

    [Test]
    [Arguments("v1/legal-documents/cookies")]
    [Arguments("v1/legal-documents/terms/versions/never")]
    [Arguments("v1/legal-documents/terms/versions/a%20b")]
    public async Task WhatWasNeverPublished_IsNotFound(string route)
    {
        using var client = app.Http();

        using var response = await client.GetAsync(Uri(route));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task WhatIsInTheDatabase_IsNeverWrittenByTheApplication_NorOverwrittenByADeployment()
    {
        await app.ExecuteAsOwnerAsync(
            """UPDATE identity.legal_documents SET text = '{"en":"Mine"}' WHERE kind = 'privacy' AND version = '0'"""
        );

        await app.MigrateAsync(FrappeApp.RuntimeRole);

        var kept = await GetAsync("v1/legal-documents/privacy/versions/0", "en");
        await app.ExecuteAsOwnerAsync(
            """UPDATE identity.legal_documents SET text = '{"en":"Example text","es":"Texto de ejemplo"}' WHERE kind = 'privacy' AND version = '0'"""
        );
        var write = async () =>
            await app.ScalarAsRuntimeAsync<string>(
                tenant: null,
                "DELETE FROM identity.legal_documents RETURNING version"
            );
        await Assert.That(kept.GetProperty("text").GetString()).IsEqualTo("Mine");
        var refusal = await Assert.That(write).Throws<PostgresException>();
        await Assert.That(refusal!.SqlState).IsEqualTo(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Test]
    [Arguments("cookies", "1", "en", "Text")]
    [Arguments("terms", "a b", "en", "Text")]
    [Arguments("terms", "..", "en", "Text")]
    [Arguments("terms", "1", "en", "")]
    [Arguments("terms", "1", "en", " ")]
    [Arguments("terms", "1", "es_AR", "Texto")]
    [Arguments("terms", "1", "es-x", "Texto")]
    [Arguments("terms", "1", "es-abcdefgh-abcdefgh-abcdefgh-abcdefgh", "Texto")]
    public async Task RowTheApplicationCouldNotRead_IsRefusedByTheDatabase(
        string kind,
        string version,
        string language,
        string text
    )
    {
        var json = JsonSerializer.Serialize(
            new Dictionary<string, string>(StringComparer.Ordinal) { [language] = text }
        );
        var act = async () => await PublishAsync(kind, version, "now()", json);

        var refusal = await Assert.That(act).Throws<PostgresException>();
        await Assert.That(refusal!.SqlState).IsEqualTo(PostgresErrorCodes.CheckViolation);
    }

    [Test]
    [Arguments("5")]
    [Arguments("null")]
    [Arguments("""["One line", "Another"]""")]
    public async Task LanguageThatHoldsSomethingElseThanAText_IsRefusedByTheDatabase(string spanish)
    {
        var json = $$"""{"en": "Text", "es": {{spanish}}}""";
        var act = async () => await PublishAsync("terms", "1", "now()", json);

        var refusal = await Assert.That(act).Throws<PostgresException>();
        await Assert.That(refusal!.SqlState).IsEqualTo(PostgresErrorCodes.CheckViolation);
    }

    [Test]
    public async Task VersionInOneLanguageOnly_IsReadInIt_ByEverybody()
    {
        await app.ExecuteAsOwnerAsync(
            """
            INSERT INTO identity.legal_documents (kind, version, text, published_at)
            VALUES ('privacy', '1999', jsonb_build_object('es', $md$# Privacidad

            Sólo en español.$md$), '1999-01-01T00:00:00Z')
            """
        );

        var english = await GetAsync("v1/legal-documents/privacy/versions/1999", "en");

        await Assert.That(english.GetProperty("locale").GetString()).IsEqualTo("es");
        await Assert.That(english.GetProperty("text").GetString()).Contains("Sólo en español.");
    }

    [Test]
    [Arguments("v1/legal-documents/privacy", "es-MX", "es")]
    [Arguments("v1/legal-documents/privacy", "fr", "en")]
    [Arguments("v1/legal-documents/terms/versions/0", "es-MX", "es")]
    [Arguments("v1/legal-documents/terms/versions/0", "fr", "en")]
    public async Task ContentLanguage_IsTheOneOfTheText_AndNotTheOneAskedFor(string route, string asked, string written)
    {
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(asked);

        using var response = await client.GetAsync(Uri(route));

        await Assert.That(response.Content.Headers.ContentLanguage).IsEquivalentTo([written]);
    }

    private static Uri Uri(string route) => new(route, UriKind.Relative);

    /// <summary>What whoever runs the platform does: adds a row, as the owner of the table.</summary>
    private Task PublishAsync(string kind, string version, string moment, string text) =>
        app.ExecuteAsOwnerAsync(
            $"INSERT INTO identity.legal_documents (kind, version, text, published_at) VALUES ('{kind}', '{version}', '{text}', {moment})"
        );

    private async Task<JsonElement> GetAsync(string route, string language)
    {
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        return await client.GetFromJsonAsync<JsonElement>(Uri(route));
    }
}
