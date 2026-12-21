using System.Text.Json;
using Frappe.Api;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// The API description of every module the Api host loads, compared with the committed snapshot: a change of the
/// contract is a diff someone approves, and what CI compares with the main branch.
/// </summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class ApiContractTests(HostsApp app)
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    [Test]
    public async Task Document_MatchesTheCommittedSnapshot()
    {
        await using var host = new HostFactory<ApiHost>(app);
        using var client = host.CreateClient();

        using var document = JsonDocument.Parse(
            await client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative))
        );

        await Verify(JsonSerializer.Serialize(document.RootElement, Indented), extension: "json")
            .UseDirectory("Snapshots")
            .UseFileName("openapi.v1");
    }

    [Test]
    public async Task Document_ShowsAClosedListOfValues_AsTextThatIsNeverNull()
    {
        await using var host = new HostFactory<ApiHost>(app);
        using var client = host.CreateClient();
        using var document = JsonDocument.Parse(
            await client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative))
        );

        var lists = document
            .RootElement.GetProperty("components")
            .GetProperty("schemas")
            .EnumerateObject()
            .Where(schema => schema.Value.TryGetProperty("enum", out _))
            .ToList();

        // Whether a property may be null is said where it is used: a null here would match both branches of a oneOf.
        await Assert.That(lists).IsNotEmpty();
        await Assert
            .That(
                lists
                    .Where(schema =>
                        !schema.Value.TryGetProperty("type", out var type)
                        || type.ValueKind != JsonValueKind.String
                        || !string.Equals(type.GetString(), "string", StringComparison.Ordinal)
                        || schema
                            .Value.GetProperty("enum")
                            .EnumerateArray()
                            .Any(value => value.ValueKind != JsonValueKind.String)
                    )
                    .Select(schema => schema.Name)
            )
            .IsEmpty();
    }
}
