using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>What the API description, generated from the endpoints, must say about them.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class OpenApiTests(WidgetsApp app)
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    [Test]
    public async Task Document_ShowsTheLimitsThatCreateEnforces_AndTypedIdsAsUuids()
    {
        using var document = JsonDocument.Parse(await DocumentAsync());
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        var part = schemas.GetProperty("WidgetPartRequest").GetProperty("properties");
        var quantity = part.GetProperty("quantity");

        await Assert.That(part.GetProperty("name").GetProperty("maxLength").GetInt32()).IsEqualTo(WidgetName.MaxLength);
        await Assert.That(quantity.GetProperty("minimum").GetInt32()).IsEqualTo(Quantity.Min);
        await Assert.That(quantity.GetProperty("maximum").GetInt32()).IsEqualTo(Quantity.Max);
        await Assert.That(quantity.GetProperty("type").GetString()).IsEqualTo("integer");
        await Assert.That(schemas.GetProperty("WidgetId").GetProperty("format").GetString()).IsEqualTo("uuid");
    }

    [Test]
    public async Task Document_DeclaresEveryRouteParameter_AndEveryOperationHasAName()
    {
        using var document = JsonDocument.Parse(await DocumentAsync());

        List<string> undeclared = [];
        List<string> unnamed = [];
        foreach (var path in document.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var operation in path.Value.EnumerateObject())
            {
                // A route that takes nothing but a body, or nothing at all, declares no parameters.
                IEnumerable<JsonElement> parameters = operation.Value.TryGetProperty("parameters", out var listed)
                    ? listed.EnumerateArray()
                    : [];
                HashSet<string> declared = new(
                    parameters
                        .Where(parameter =>
                            string.Equals(parameter.GetProperty("in").GetString(), "path", StringComparison.Ordinal)
                        )
                        .Select(parameter => parameter.GetProperty("name").GetString()!),
                    StringComparer.Ordinal
                );
                undeclared.AddRange(
                    path.Name.Split('/')
                        .Where(segment => segment.StartsWith('{', StringComparison.Ordinal))
                        .Select(segment => segment.Trim('{', '}'))
                        .Where(name => !declared.Contains(name))
                        .Select(name => $"{operation.Name} {path.Name}: {name}")
                );
                if (!operation.Value.TryGetProperty("operationId", out _))
                    unnamed.Add($"{operation.Name} {path.Name}");
            }
        }

        await Assert.That(undeclared).IsEmpty();
        await Assert.That(unnamed).IsEmpty();
    }

    [Test]
    public async Task Document_ClosesWhatIsSent_AndNeverWhatIsAnswered()
    {
        using var document = JsonDocument.Parse(await DocumentAsync());
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        string[] closed = [.. schemas.EnumerateObject().Where(one => IsClosed(one.Value)).Select(one => one.Name)];

        await Assert.That(closed).Contains("AssembleWidgetRequest").And.Contains("WidgetPartRequest");
        await Assert.That(closed).DoesNotContain("ProblemBody").And.DoesNotContain("WidgetResponse");
    }

    [Test]
    public async Task Document_NeverFlattensAReferenceIntoSiblingIdAndName()
    {
        using var document = JsonDocument.Parse(await DocumentAsync());

        await Assert.That(OpenApiLint.FlattenedReferences(document.RootElement)).IsEmpty();
    }

    [Test]
    public async Task Lint_RejectsSiblingIdAndName_WhereverTheyAreNested()
    {
        using var document = JsonDocument.Parse(
            """
            {
              "components": {
                "schemas": {
                  "Good": { "properties": { "id": {}, "name": {}, "category": { "properties": { "id": {}, "name": {} } } } },
                  "Flat": { "properties": { "categoryId": {}, "categoryName": {} } },
                  "Deep": { "properties": { "lines": { "items": { "properties": { "itemId": {}, "itemName": {} } } } } }
                }
              }
            }
            """
        );

        var found = OpenApiLint.FlattenedReferences(document.RootElement);

        await Assert.That(found).IsEquivalentTo(["Flat: categoryId + categoryName", "Deep.lines[]: itemId + itemName"]);
    }

    private static bool IsClosed(JsonElement schema) =>
        schema.TryGetProperty("additionalProperties", out var others) && others.ValueKind is JsonValueKind.False;

    private async Task<string> DocumentAsync()
    {
        using var client = app.Http();
        using var response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative));
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return JsonSerializer.Serialize(document.RootElement, Indented);
    }
}
