namespace Frappe.Media.IntegrationTests.Store;

/// <summary>A request that needs a dependency that is out of reach is told so, and how long to wait.</summary>
[ClassDataSource<StoreDownApp>(Shared = SharedType.PerClass)]
public sealed class StoreDownTests(StoreDownApp app)
{
    [Test]
    public async Task RequestThatNeedsADependencyOutOfReach_Answers503_WithADetail_AndHowLongToWait()
    {
        var tenant = await app.NewTenantAsync();

        using var answer = await app.AskForUploadAsync(tenant, new { contentType = "image/png", length = 10 });

        using var problem = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
        await Assert.That(answer.Headers.RetryAfter!.Delta).IsEqualTo(TimeSpan.FromSeconds(10));
        await Assert.That(answer.Content.Headers.ContentType!.MediaType).IsEqualTo("application/problem+json");
        await Assert
            .That(problem.RootElement.GetProperty("code").GetString())
            .IsEqualTo(PlatformErrors.DependencyUnavailableCode);

        // It says nothing of what the platform is made of.
        await Assert
            .That(problem.RootElement.GetProperty("detail").GetString())
            .IsEqualTo(
                "Something this request needs is out of reach: wait the seconds Retry-After says, then send it again."
            );
    }
}
