using Frappe.Testing.Http;
using Microsoft.AspNetCore.Builder;

namespace Frappe.Api.IntegrationTests;

/// <summary>The liveness route of the Api host.</summary>
public sealed class HealthRouteTests
{
    [Test]
    public async Task Health_answers_ok_while_the_host_is_up()
    {
        await using var app = WebApplication.CreateBuilder().AddFrappeApi().Build();
        app.MapFrappeApi();

        var answer = await app.SendAsync("GET /health");

        await Assert.That(answer.Status).IsEqualTo(200);
    }
}
