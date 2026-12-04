using System.Text.Json;
using Frappe.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;

namespace Frappe.Endpoints.UnitTests;

/// <summary>S7: a Result answers over HTTP as a body, or as problem details whose status follows the kind with the highest precedence.</summary>
public sealed class ResultHttpExtensionsTests
{
    [Test]
    public async Task A_successful_result_without_a_value_answers_204()
    {
        // Act
        var (status, _, _) = await ExecuteAsync(Result.Success().ToHttpResult());

        // Assert
        await Assert.That(status).IsEqualTo(204);
    }

    [Test]
    public async Task A_created_result_answers_201_with_the_location_and_the_mapped_response()
    {
        // Arrange
        Result<int> placed = 7;

        // Act
        var (status, location, body) = await ExecuteCreatedAsync(placed.ToCreated(id => $"/orders/{id}", id => new { orderId = id }));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(status).IsEqualTo(201);
            await Assert.That(location).IsEqualTo("/orders/7");
            await Assert.That(body.GetProperty("orderId").GetInt32()).IsEqualTo(7);
        }
    }

    [Test]
    public async Task A_failed_result_to_create_answers_its_problem_details()
    {
        // Arrange
        Result<int> placed = new InvalidValueError("sample.order.no_lines");

        // Act
        var (status, location, body) = await ExecuteCreatedAsync(placed.ToCreated(id => $"/orders/{id}", id => new { orderId = id }));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(status).IsEqualTo(422);
            await Assert.That(location).IsNull();
            await Assert.That(body.GetProperty("code").GetString()).IsEqualTo("sample.order.no_lines");
        }
    }

    [Test]
    public async Task A_successful_result_answers_200_with_the_mapped_response()
    {
        // Arrange
        Result<int> placed = 7;

        // Act
        var (status, _, body) = await ExecuteAsync(placed.ToHttpResult(id => new { orderId = id }));

        // Assert
        await Assert.That(status).IsEqualTo(200);
        await Assert.That(body.GetProperty("orderId").GetInt32()).IsEqualTo(7);
    }

    [Test]
    public async Task A_not_found_error_answers_404_problem_details()
    {
        // Arrange
        Result<int> placed = new NotFoundError("sample.order.not_found", ("orderId", 7));

        // Act
        var (status, contentType, body) = await ExecuteAsync(placed.ToHttpResult(id => new { orderId = id }));

        // Assert
        await Assert.That(status).IsEqualTo(404);
        await Assert.That(contentType).IsEqualTo("application/problem+json");
        await Assert.That(body.GetProperty("code").GetString()).IsEqualTo("sample.order.not_found");
        var error = body.GetProperty("errors")[0];
        await Assert.That(error.GetProperty("code").GetString()).IsEqualTo("sample.order.not_found");
        await Assert.That(error.GetProperty("parameters").GetProperty("orderId").GetInt32()).IsEqualTo(7);
    }

    [Test]
    public async Task An_invalid_value_error_answers_422_problem_details()
    {
        // Arrange
        Result result = new InvalidValueError("sample.order.quantity_invalid");

        // Act
        var (status, contentType, body) = await ExecuteAsync(result.ToHttpResult());

        // Assert
        await Assert.That(status).IsEqualTo(422);
        await Assert.That(contentType).IsEqualTo("application/problem+json");
        await Assert.That(body.GetProperty("code").GetString()).IsEqualTo("sample.order.quantity_invalid");
    }

    [Test]
    public async Task A_rule_violation_error_answers_422_problem_details()
    {
        // Arrange
        Result result = new RuleViolationError("sample.order.closed");

        // Act
        var (status, contentType, body) = await ExecuteAsync(result.ToHttpResult());

        // Assert
        await Assert.That(status).IsEqualTo(422);
        await Assert.That(contentType).IsEqualTo("application/problem+json");
        await Assert.That(body.GetProperty("code").GetString()).IsEqualTo("sample.order.closed");
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Not_found_outranks_invalid_value_whatever_their_order(bool notFoundFirst)
    {
        // Arrange
        Error notFound = new NotFoundError("sample.order.not_found");
        Error invalid = new InvalidValueError("sample.order.quantity_invalid");
        Error[] errors = notFoundFirst ? [notFound, invalid] : [invalid, notFound];
        Result result = new Failure(errors);

        // Act
        var (status, _, body) = await ExecuteAsync(result.ToHttpResult());

        // Assert
        await Assert.That(status).IsEqualTo(404);
        await Assert.That(body.GetProperty("code").GetString()).IsEqualTo("sample.order.not_found");
        await Assert.That(body.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("code").GetString()!).ToArray())
            .IsEquivalentTo(errors.Select(e => e.Code).ToArray(), CollectionOrdering.Matching);
    }

    private static async Task<(int Status, string? Location, JsonElement Body)> ExecuteCreatedAsync(IResult result)
    {
        using var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = body;

        await result.ExecuteAsync(context);

        var json = JsonDocument.Parse(body.ToArray()).RootElement.Clone();
        return (context.Response.StatusCode, context.Response.Headers.Location.FirstOrDefault(), json);
    }

    private static async Task<(int Status, string? ContentType, JsonElement Body)> ExecuteAsync(IResult result)
    {
        using var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = body;

        await result.ExecuteAsync(context);

        var json = body.Length == 0 ? default : JsonDocument.Parse(body.ToArray()).RootElement.Clone();
        return (context.Response.StatusCode, context.Response.ContentType, json);
    }
}
