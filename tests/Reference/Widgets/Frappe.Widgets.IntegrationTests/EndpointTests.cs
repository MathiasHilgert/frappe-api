using System.Net;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>The HTTP surface, end to end: route group, tenant, unit of work and the shape of every answer.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class EndpointTests(WidgetsApp app)
{
    private static readonly object Sprocket = new
    {
        name = "Sprocket",
        parts = new[] { new { name = "Bolt", quantity = 4 } },
    };

    [Test]
    public async Task Post_CreatesTheWidget_AndPointsAtIt_WithTheGroupPrefixInTheLocation()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var created = await client.PostOnceAsync("widgets", Sprocket);

        var id = await created.Content.ReadFromJsonAsync<Guid>();
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(created.Headers.Location!.OriginalString).IsEqualTo($"/v1/businesses/{tenant}/widgets/{id}");

        using var read = await client.GetAsync(created.Headers.Location);
        using var widget = JsonDocument.Parse(await read.Content.ReadAsStringAsync());
        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(widget.RootElement.GetProperty("id").GetGuid()).IsEqualTo(id);
        await Assert.That(widget.RootElement.GetProperty("status").GetString()).IsEqualTo("active");
        await Assert.That(widget.RootElement.GetProperty("parts")[0].GetProperty("quantity").GetInt32()).IsEqualTo(4);
    }

    [Test]
    public async Task Get_OfOneAggregate_CarriesItsVersionAsTheETag()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var created = await client.PostOnceAsync("widgets", Sprocket);

        using var read = await client.GetAsync(created.Headers.Location);

        using var widget = JsonDocument.Parse(await read.Content.ReadAsStringAsync());
        var version = widget.RootElement.GetProperty("version").GetInt64();
        await Assert.That(read.Headers.ETag!.Tag).IsEqualTo($"\"{version}\"");
    }

    [Test]
    public async Task Post_WithSeveralInvalidFields_Answers400_ListingEveryErrorWithItsPath()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        var body = new
        {
            name = " ",
            parts = new[] { new { name = "Bolt", quantity = 4 }, new { name = string.Empty, quantity = 0 } },
        };

        using var response = await client.PostOnceAsync("widgets", body);

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = problem
            .RootElement.GetProperty("errors")
            .EnumerateArray()
            .Select(error => $"{error.GetProperty("field").GetString()}={error.GetProperty("code").GetString()}")
            .Order(StringComparer.Ordinal)
            .ToArray();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(response.Content.Headers.ContentType!.MediaType).IsEqualTo("application/problem+json");
        await Assert.That(problem.RootElement.GetProperty("traceId").GetString()).IsNotEmpty();
        await Assert
            .That(errors)
            .IsEquivalentTo([
                "name=widgets.widget_name.blank",
                "parts[1].name=widgets.widget_name.blank",
                "parts[1].quantity=widgets.quantity.out_of_range",
            ]);
    }

    [Test]
    public async Task Post_ThatTheHandlerRefuses_AnswersItsError_AndChangesNothing()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var first = await client.PostOnceAsync("widgets", Sprocket);

        using var second = await client.PostOnceAsync("widgets", Sprocket);

        using var problem = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo("widgets.widget.name_taken");
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets"))
            .IsEqualTo(1);
    }

    [Test]
    public async Task Get_OfAWidgetOfAnotherTenant_Answers404()
    {
        var owner = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();
        using var client = app.HttpFor(owner, WidgetsClient.Permissions);
        using var created = await client.PostOnceAsync("widgets", Sprocket);
        var id = await created.Content.ReadFromJsonAsync<Guid>();
        using var stranger = app.HttpFor(other, WidgetsClient.Permissions);

        using var response = await stranger.GetAsync(new Uri($"widgets/{id}", UriKind.Relative));

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo("widgets.widget.not_found");
    }

    [Test]
    public async Task Request_WithoutASession_Answers401()
    {
        using var client = app.Http(session: null, await app.NewTenantAsync());

        using var response = await client.PostOnceAsync("widgets", Sprocket);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await CodeAsync(response)).IsEqualTo("platform.request.unauthenticated");
    }

    [Test]
    public async Task Request_WithACredentialNobodyAccepts_Answers401()
    {
        using var client = app.Http(session: null, await app.NewTenantAsync());
        client.DefaultRequestHeaders.Authorization = new("Bearer", "not-a-token");

        using var response = await client.GetAsync(new Uri($"widgets/{Guid.CreateVersion7()}", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Request_WithoutThePermission_Answers403_AndChangesNothing()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, "widgets.widget.view");

        using var response = await client.PostOnceAsync("widgets", Sprocket);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await CodeAsync(response)).IsEqualTo("platform.request.forbidden");
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets"))
            .IsEqualTo(0);
    }

    [Test]
    public async Task SessionPinnedToAnotherTenant_Answers404_NotForbidden()
    {
        var pinned = await app.NewTenantAsync();
        var named = await app.NewTenantAsync();
        using var client = app.Http(
            new TestSession { Pinned = pinned, Permissions = WidgetsClient.Permissions },
            named
        );

        using var response = await client.PostOnceAsync("widgets", Sprocket);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await CodeAsync(response)).IsEqualTo("platform.request.not_found");
    }

    [Test]
    public async Task SessionPinnedToTheTenantOfTheUrl_IsServed()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.Http(
            new TestSession { Pinned = tenant, Permissions = WidgetsClient.Permissions },
            tenant
        );

        using var response = await client.PostOnceAsync("widgets", Sprocket);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task UnpinnedSession_ThatIsNotAMemberOfTheTenant_Answers404()
    {
        var member = await app.NewTenantAsync();
        var named = await app.NewTenantAsync();
        using var client = app.Http(
            new TestSession { Memberships = [member], Permissions = WidgetsClient.Permissions },
            named
        );

        using var response = await client.PostOnceAsync("widgets", Sprocket);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Route_WithATenantThatIsNotAnId_IsNoRoute()
    {
        using var client = app.Http(new TestSession { Permissions = WidgetsClient.Permissions });

        using var response = await client.GetAsync(new Uri("v1/businesses/acme/widgets/1", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return problem.RootElement.GetProperty("code").GetString();
    }
}
