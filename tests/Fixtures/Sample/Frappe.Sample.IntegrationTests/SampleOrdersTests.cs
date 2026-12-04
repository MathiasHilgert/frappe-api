using System.Text.Json;
using Frappe.Sample.Api;
using Frappe.Sample.Infrastructure;
using Frappe.Testing.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;

namespace Frappe.Sample.IntegrationTests;

/// <summary>
/// S8: the sample module composed as a host composes it, with every registration checked at build: one request per route and one per
/// error kind. Each test builds its own application, so no order is shared (TEST-16).
/// </summary>
public sealed class SampleOrdersTests
{
    private const string PlaceOrder = "POST /orders";
    private const string CancelOrder = "POST /orders/{orderId:guid}/cancel";
    private const string GetOrders = "GET /orders";
    private const string GetOrder = "GET /orders/{orderId:guid}";
    private const string CoffeeOrder = """{ "lines": [{ "product": "coffee", "quantity": 2 }] }""";

    [Test]
    public async Task Placing_an_order_answers_201_with_its_id_and_location()
    {
        // Arrange
        await using var app = Sample();

        // Act
        var answer = await app.SendAsync(PlaceOrder, json: CoffeeOrder);

        // Assert
        var orderId = Json(answer).GetProperty("orderId").GetGuid();
        using (Assert.Multiple())
        {
            await Assert.That(answer.Status).IsEqualTo(201);
            await Assert.That(orderId).IsNotEqualTo(Guid.Empty);
            await Assert.That(answer.Location).IsEqualTo($"/orders/{orderId}");
        }
    }

    [Test]
    public async Task Cancelling_an_order_answers_204()
    {
        // Arrange
        await using var app = Sample();
        var orderId = await PlacedAsync(app);

        // Act
        var answer = await app.SendAsync(CancelOrder, route: new { orderId });

        // Assert
        await Assert.That(answer.Status).IsEqualTo(204);
    }

    [Test]
    public async Task Getting_the_orders_answers_every_order()
    {
        // Arrange
        await using var app = Sample();
        var orderId = await PlacedAsync(app);

        // Act
        var answer = await app.SendAsync(GetOrders);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(answer.Status).IsEqualTo(200);
            await Assert.That(Json(answer).GetProperty("orders").EnumerateArray().Select(order => order.GetProperty("orderId").GetGuid()))
                .IsEquivalentTo([orderId]);
        }
    }

    [Test]
    public async Task Getting_the_location_of_a_placed_order_answers_that_order()
    {
        // Arrange
        await using var app = Sample();
        var placed = await app.SendAsync(PlaceOrder, json: CoffeeOrder);
        var orderId = Json(placed).GetProperty("orderId").GetGuid();

        // Act
        var answer = await app.SendAsync(GetOrder, route: new { orderId });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(placed.Location).IsEqualTo($"/orders/{orderId}");
            await Assert.That(answer.Status).IsEqualTo(200);
            await Assert.That(Json(answer).GetProperty("orderId").GetGuid()).IsEqualTo(orderId);
        }
    }

    [Test]
    public async Task Getting_an_unknown_order_answers_404()
    {
        // Arrange
        await using var app = Sample();

        // Act
        var answer = await app.SendAsync(GetOrder, route: new { orderId = Guid.Parse("0193a1b2-0000-7000-8000-000000000009") });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(answer.Status).IsEqualTo(404);
            await Assert.That(Json(answer).GetProperty("code").GetString()).IsEqualTo("sample.order.not_found");
        }
    }

    [Test]
    public async Task A_quantity_below_one_answers_422()
    {
        // Arrange
        await using var app = Sample();

        // Act
        var answer = await app.SendAsync(PlaceOrder, json: """{ "lines": [{ "product": "coffee", "quantity": 0 }] }""");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(answer.Status).IsEqualTo(422);
            await Assert.That(Json(answer).GetProperty("code").GetString()).IsEqualTo("sample.order.quantity_below_one");
        }
    }

    [Test]
    public async Task An_order_with_no_lines_answers_422()
    {
        // Arrange
        await using var app = Sample();

        // Act
        var answer = await app.SendAsync(PlaceOrder, json: "{}");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(answer.Status).IsEqualTo(422);
            await Assert.That(Json(answer).GetProperty("code").GetString()).IsEqualTo("sample.order.no_lines");
        }
    }

    [Test]
    public async Task Cancelling_an_unknown_order_answers_404()
    {
        // Arrange
        await using var app = Sample();

        // Act
        var answer = await app.SendAsync(CancelOrder, route: new { orderId = Guid.Parse("0193a1b2-0000-7000-8000-000000000009") });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(answer.Status).IsEqualTo(404);
            await Assert.That(Json(answer).GetProperty("code").GetString()).IsEqualTo("sample.order.not_found");
        }
    }

    [Test]
    public async Task Cancelling_a_cancelled_order_answers_422()
    {
        // Arrange
        await using var app = Sample();
        var orderId = await PlacedAsync(app);
        await app.SendAsync(CancelOrder, route: new { orderId });

        // Act
        var answer = await app.SendAsync(CancelOrder, route: new { orderId });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(answer.Status).IsEqualTo(422);
            await Assert.That(Json(answer).GetProperty("code").GetString()).IsEqualTo("sample.order.already_cancelled");
        }
    }

    private static WebApplication Sample()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Host.UseDefaultServiceProvider(options =>
        {
            options.ValidateOnBuild = true;
            options.ValidateScopes = true;
        });
        builder.AddSample();
        var app = builder.Build();
        app.MapSample();
        return app;
    }

    private static async Task<Guid> PlacedAsync(WebApplication app)
    {
        var placed = await app.SendAsync(PlaceOrder, json: CoffeeOrder);
        return Json(placed).GetProperty("orderId").GetGuid();
    }

    private static JsonElement Json(HttpAnswer answer)
    {
        using var document = JsonDocument.Parse(answer.Body);
        return document.RootElement.Clone();
    }
}
