using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Frappe.Api;
using Frappe.Hosting.Defaults.Internal.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// A body that cannot be taken as it came says which of its fields is wrong, and nothing of the code.
/// </summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class RequestBodyTests(HostsApp app)
{
    private const string Required = "platform.request.field_required";
    private const string Unreadable = "platform.request.field_unreadable";

    [Test]
    [Arguments("{}", Required, "day", "isPublic")]
    [Arguments("""{ "day": "monday" }""", Required, "isPublic")]
    [Arguments("""{ "day": "monday", "isPublic": true, "part": {} }""", Required, "part.quantity")]
    [Arguments(
        """{ "day": "monday", "isPublic": true, "parts": [{ "quantity": 1 }, { "note": "x" }] }""",
        Required,
        "parts[1].quantity"
    )]
    [Arguments("""{ "day": "monday", "day": "friday", "isPublic": true }""", Unreadable, "day")]
    [Arguments("""{ "day": "monday", "Day": "monday", "isPublic": true }""", Unreadable, "Day")]
    [Arguments(
        """{ "day": "monday", "isPublic": true, "parts": [{ "quantity": 1, "note": "a", "note": "b" }] }""",
        Unreadable,
        "parts[0].note"
    )]
    [Arguments("""{ "day": "monday", "isPublic": true, "names": { "es": "a", "es": "b" } }""", Unreadable, "names.es")]
    public async Task Body_ThatLacksAFieldOrSaysOneTwice_NamesIt(string body, string code, params string[] fields)
    {
        await using var api = await ApiEdge.StartAsync();
        using StringContent content = new(body, Encoding.UTF8, "application/json");

        using var response = await api.Client.PostAsync(new Uri("/read", UriKind.Relative), content);

        var answer = await response.Content.ReadAsStringAsync();
        var errors = JsonElement.Parse(answer).GetProperty("errors").EnumerateArray().ToArray();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(errors.Select(error => error.GetProperty("field").GetString()!)).IsEquivalentTo(fields);
        await Assert.That(errors).All(error => error.GetProperty("code").ValueEquals(code));
        await Assert.That(errors).All(error => error.GetProperty("detail").GetString() is { Length: > 0 });
        await Assert
            .That(answer)
            .DoesNotContain("Request")
            .And.DoesNotContain("System.")
            .And.DoesNotContain("JSON des");
    }

    [Test]
    public async Task Body_ThatIsWhole_IsRead()
    {
        await using var api = await ApiEdge.StartAsync();
        using StringContent content = new(
            """{ "day": "monday", "isPublic": true }""",
            Encoding.UTF8,
            "application/json"
        );

        using var response = await api.Client.PostAsync(new Uri("/read", UriKind.Relative), content);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    /// <summary>
    /// The names come from a message of the framework, which cuts a long list short. This looks at every body of the
    /// API, and at whatever is inside one.
    /// </summary>
    [Test]
    public async Task EveryFieldThatMustCome_IsNamed_InEveryBodyOfTheApi()
    {
        await using var host = new HostFactory<ApiHost>(app);
        var demanding = BodiesOf(host).Where(type => type.Properties.Any(property => property.IsRequired)).ToArray();
        await Assert.That(demanding.Length).IsGreaterThan(5);

        foreach (var type in demanding)
        {
            var failure = await Assert.That(() => JsonSerializer.Deserialize("{}", type)).Throws<JsonException>();

            await Assert
                .That(Problems.MissingIn(failure!.Message))
                .IsEquivalentTo(
                    type.Properties.Where(property => property.IsRequired).Select(property => property.Name)
                )
                .Because(type.Type.Name);
        }
    }

    /// <summary>
    /// A number, an identifier or an option that did not come reads as the first of its kind: somebody who left out
    /// which document they accept had accepted the terms.
    /// </summary>
    [Test]
    public async Task WhatIsNeverEmpty_MustCome_InEveryBodyOfTheApi()
    {
        await using var host = new HostFactory<ApiHost>(app);

        var read = BodiesOf(host)
            .Where(type => type.Type.FullName!.StartsWith("Frappe.", StringComparison.Ordinal))
            .SelectMany(type => type.Properties.Select(property => (type.Type.Name, Property: property)))
            .Where(one =>
                one.Property.AssociatedParameter
                    is { HasDefaultValue: false, ParameterType: { IsValueType: true } type }
                && Nullable.GetUnderlyingType(type) is null
            )
            .ToList();

        await Assert.That(read.Count).IsGreaterThan(5);
        await Assert
            .That(read.Where(one => !one.Property.IsRequired).Select(one => $"{one.Name}.{one.Property.Name}"))
            .IsEmpty();
    }

    private static IEnumerable<JsonTypeInfo> BodiesOf(HostFactory<ApiHost> host)
    {
        var json = host.Services.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        var bodies = host
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .SelectMany(route => route.Metadata.OfType<MethodInfo>().Take(1))
            .SelectMany(method => method.GetParameters())
            .Select(parameter => parameter.ParameterType)
            .Where(type => type.Name.EndsWith("Request", StringComparison.Ordinal));
        return WithWhatIsInside(bodies, json);
    }

    private static IEnumerable<JsonTypeInfo> WithWhatIsInside(IEnumerable<Type> bodies, JsonSerializerOptions json)
    {
        Dictionary<Type, JsonTypeInfo> known = [];
        Queue<Type> waiting = new(bodies);
        while (waiting.TryDequeue(out var type))
        {
            if (known.ContainsKey(type))
                continue;

            var read = json.GetTypeInfo(type);
            known[type] = read;
            foreach (var property in read.Properties)
                waiting.Enqueue(Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType);

            if (read.ElementType is { } element)
                waiting.Enqueue(element);
        }

        return known.Values.Where(type => type.Kind == JsonTypeInfoKind.Object);
    }
}
