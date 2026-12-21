using System.Net;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A request that needs a dependency that is out of reach is told so, and how long to wait.</summary>
[ClassDataSource<BlobsDownApp>(Shared = SharedType.PerClass)]
public sealed class DependencyDownTests(BlobsDownApp app)
{
    [Test]
    public async Task RequestThatNeedsADependencyOutOfReach_Answers503_WithADetail_AndHowLongToWait()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        using var photo = await client.GetAsync(new Uri($"widgets/{Guid.CreateVersion7()}/photo", UriKind.Relative));
        using var widgets = await client.GetAsync(new Uri("widgets", UriKind.Relative));

        using var problem = JsonDocument.Parse(await photo.Content.ReadAsStringAsync());
        await Assert.That(photo.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
        await Assert.That(photo.Headers.RetryAfter!.Delta).IsEqualTo(TimeSpan.FromSeconds(10));
        await Assert.That(photo.Content.Headers.ContentType!.MediaType).IsEqualTo("application/problem+json");
        await Assert
            .That(problem.RootElement.GetProperty("code").GetString())
            .IsEqualTo(PlatformErrors.DependencyUnavailableCode);

        // It says nothing of what the platform is made of.
        await Assert
            .That(problem.RootElement.GetProperty("detail").GetString())
            .IsEqualTo(
                "Something this request needs is out of reach: wait the seconds Retry-After says, then send it again."
            );

        // What does not need it is still answered.
        await Assert.That(widgets.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }
}
