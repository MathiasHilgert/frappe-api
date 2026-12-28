namespace Frappe.Cli.Scaffolding;

/// <summary>Gives a use case its HTTP trigger, with the record of what a caller sends and the tests of both.</summary>
internal static class EndpointGenerator
{
    public static void Generate(Workspace files, Message message)
    {
        if (message.Permission is null)
            throw new InvalidOperationException(
                $"{message.Name} asks for no [Permission], and this creates the endpoint of one that does. A [Public] or [Self] one is written by hand: copy ListMaterials or GetOwnTechnician. A [System] one has none."
            );

        CheckNoun(message);
        if (message.Body.Count > 0 && !message.IsQuery)
        {
            Request(files, message);
            RequestTests(files, message);
        }

        Endpoint(files, message);
        Tests(files, message);
    }

    /// <summary>A route has no verbs, and nobody can derive from <c>Serve</c> that what happens is a <c>Service</c>.</summary>
    private static void CheckNoun(Message message)
    {
        if (!message.Changes)
        {
            if (message.Noun is not null)
                throw new InvalidOperationException(
                    $"{message.Name} changes nothing that exists, so its route needs no noun: drop --noun."
                );
            return;
        }

        if (message.Noun is not { } noun)
            throw new InvalidOperationException(
                $"Name what {message.Name} does with a noun, which its route ends with: --noun Archival for ArchiveWidget."
            );

        if (!Words.IsPascal(noun))
            throw new InvalidOperationException($"'{noun}' is not a noun in PascalCase, for example Archival.");
    }

    /// <summary>The path of a use case below its business, with the id of its aggregate where it has one.</summary>
    private static string Route(Message message)
    {
        var aggregate = message.Aggregate;
        if (!message.IsAboutOne)
            return "/" + aggregate.Route;

        var one = $"/{aggregate.Route}/{{{aggregate.IdVariable}}}";
        var noun = message.Noun ?? Part(message);
        return noun.Length == 0 ? one : $"{one}/{Words.Kebab(noun)}";
    }

    /// <summary>What a query reads of its aggregate: nothing of <c>GetOrder</c>, <c>Summary</c> of <c>GetOrderSummary</c>.</summary>
    private static string Part(Message query)
    {
        var part = query.Name.Replace(query.Aggregate.Name, string.Empty, StringComparison.Ordinal);
        return part.StartsWith("Get", StringComparison.Ordinal) ? part["Get".Length..] : part;
    }

    private static void Request(Workspace files, Message message)
    {
        var fields = message.Body.Select(field =>
            field.Kind == FieldKind.Value
                ? $"[property: MapsTo<{field.Type}>] {field.Primitive} {field.Name}"
                : $"{field.Primitive} {field.Name}"
        );
        var values = message
            .Body.Where(field => field.Kind == FieldKind.Value)
            .Select(field =>
                $"var {Words.Camel(field.Name)} = v.Field(\"{field.Json}\", {field.Type}.Create({field.Name}));"
            );
        var arguments = message.Fields.Select(field =>
            message.Body.Contains(field) ? Argument(field) : message.Aggregate.IdVariable
        );
        var command = $"Application.{message.Aggregate.Plural}.{message.Name}.{message.Name}";
        files.Create(
            Path.Combine(message.Folder(message.Module.Presentation), message.Name + "Request.cs"),
            CodeFile.Write(
                message.Namespace("Presentation"),
                [Namespaces.Http, Namespaces.Primitives, .. Owners(message)],
                $$"""
                internal sealed record {{message.Name}}Request({{string.Join(", ", fields)}})
                {
                    public Result<{{command}}> ToCommand({{Target(message)}})
                    {
                        var v = new RequestValidator();
                        {{string.Join('\n', values)}}
                        return v.Build(() => new {{command}}({{string.Join(", ", arguments)}}));
                    }
                }
                """
            )
        );
    }

    private static void Endpoint(Workspace files, Message message)
    {
        var kind = message.IsQuery ? "Query" : "Command";
        var convention = message switch
        {
            { Creates: true } => ".RequireIdempotency()",
            { IsQuery: false } => ".WithIfMatch()",
            _ => string.Empty,
        };
        List<string> usings = [.. Namespaces.Endpoint, $"{kind} = {message.Namespace("Application")}.{message.Name}"];
        if (message.IsQuery)
            usings.Add(message.Namespace("Application"));
        if (message.IsAboutOne || message.Creates)
            usings.Add(message.Aggregate.Namespace("Domain"));

        files.Create(
            Path.Combine(message.Folder(message.Module.Presentation), message.Name + "Endpoint.cs"),
            CodeFile.Write(
                message.Namespace("Presentation"),
                usings,
                $$"""
                internal sealed class {{message.Name}}Endpoint : IEndpoint
                {
                    public void Map(IEndpointRouteBuilder app) =>
                        app.{{(message.IsQuery ? "MapGet" : "MapPost")}}(
                            "{{Route(message)}}",
                            async Task<Results<{{Success(
                    message
                )}}, ValidationProblem, ProblemHttpResult>> ({{Parameters(message, kind)}}) =>
                            {
                                {{Handle(message, kind)}}
                                return result.{{Answer(message)}};
                            }
                        ){{convention}};
                }
                """
            )
        );
    }

    private static bool HasBody(Message message) => message.Body.Count > 0 && !message.IsQuery;

    private static string Success(Message message) =>
        message switch
        {
            { Creates: true } => $"Created<{message.Value}>",
            { Value: { } value } => $"Ok<{value}>",
            _ => "NoContent",
        };

    private static string Answer(Message message) =>
        message switch
        {
            { Creates: true } =>
                $"ToCreated(id => $\"/v1/businesses/{{businessId}}/{message.Aggregate.Route}/{{id.Value}}\")",
            { Value: not null } => "ToOk()",
            _ => "ToNoContent()",
        };

    private static string Parameters(Message message, string kind)
    {
        List<string> parameters = [];
        if (message.Creates)
            parameters.Add("Guid businessId");
        if (message.IsAboutOne)
            parameters.Add(Target(message));
        if (HasBody(message))
            parameters.Add($"{message.Name}Request request");
        parameters.Add($"I{kind}Handler<{kind}, {message.Result}> handler");
        parameters.Add("CancellationToken cancellationToken");
        return string.Join(", ", parameters);
    }

    private static string Handle(Message message, string kind)
    {
        var target = message.IsAboutOne ? message.Aggregate.IdVariable : string.Empty;
        return HasBody(message)
            ? $"""
                var command = request.ToCommand({target});
                if (command.IsFailure)
                    return command.ToValidationProblem();

                var result = await handler.Handle(command.Value, cancellationToken);
                """
            : $"var result = await handler.Handle(new {kind}({target}), cancellationToken);";
    }

    private static string Argument(Field field) =>
        field.Kind switch
        {
            FieldKind.Value => Words.Camel(field.Name),
            FieldKind.Id => $"new {field.Type}({field.Name})",
            _ => field.Name,
        };

    private static void RequestTests(Workspace files, Message message)
    {
        var samples = message.Body.Select(field => field.Sample);
        var blanks = message.Body.Select(field =>
            field is { Kind: FieldKind.Value, Primitive: "string" } ? "\" \"" : field.Sample
        );
        var argument = message.IsAboutOne ? message.Aggregate.Id + ".New()" : string.Empty;
        var refused = message.Body.Any(field => field is { Kind: FieldKind.Value, Primitive: "string" })
            ? $$"""


                    [Test]
                    public async Task BlankRequest_IsRefused() =>
                        await Assert.That(new {{message.Name}}Request({{string.Join(
                    ", ",
                    blanks
                )}}).ToCommand({{argument}}).IsFailure).IsTrue();
                """
            : string.Empty;
        files.Create(
            Path.Combine(message.Module.UnitTests, message.Aggregate.Plural, message.Name + "RequestTests.cs"),
            CodeFile.Write(
                $"Frappe.{message.Module.Name}.UnitTests.{message.Aggregate.Plural}",
                [
                    message.Namespace("Presentation"),
                    .. message.IsAboutOne ? [message.Aggregate.Namespace("Domain")] : Array.Empty<string>(),
                ],
                $$"""
                public sealed class {{message.Name}}RequestTests
                {
                    [Test]
                    public async Task ValidRequest_BecomesTheCommand() =>
                        await Assert.That(new {{message.Name}}Request({{string.Join(
                    ", ",
                    samples
                )}}).ToCommand({{argument}}).IsSuccess).IsTrue();{{refused}}
                }
                """
            )
        );
    }

    private static void Tests(Workspace files, Message message)
    {
        var (aggregate, module, name) = (message.Aggregate, message.Module, message.Name);
        var status = message switch
        {
            { Creates: true } => "Created",
            { Value: not null } => "OK",
            _ => "NoContent",
        };
        List<string> usings = ["System.Net"];
        if (message.Creates)
            usings.Add("Frappe.Platform.Testing");
        if (message.IsAboutOne)
            usings.Add(aggregate.Namespace("Domain"));

        files.Create(
            Path.Combine(module.IntegrationTests, aggregate.Plural, name + "EndpointTests.cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.IntegrationTests.{aggregate.Plural}",
                usings,
                $$"""
                [ClassDataSource<{{module.Name}}App>(Shared = SharedType.PerTestSession)]
                public sealed class {{name}}EndpointTests({{module.Name}}App app)
                {
                    private const string Permission = "{{message.Permission}}";

                    {{Scenario(
                    message,
                    $"{name}_WithItsPermission_Succeeds",
                    "app.HttpFor(tenant, Permission)",
                    status
                )}}

                    {{Scenario(
                    message,
                    $"{name}_WithoutItsPermission_IsForbidden",
                    "app.HttpFor(tenant)",
                    "Forbidden"
                )}}

                    {{OtherTenant(message)}}

                    {{Call(message)}}
                }
                """
            )
        );
    }

    private static string Scenario(Message message, string test, string client, string status)
    {
        var arrange = message.IsAboutOne
            ? $"var id = await app.New{message.Aggregate.Name}Async(tenant);"
            : string.Empty;
        return $$"""
            [Test]
            public async Task {{test}}()
            {
                var tenant = await app.NewTenantAsync();
                {{arrange}}
                using var client = {{client}};

                using var response = await CallAsync(client{{(message.IsAboutOne ? ", id" : string.Empty)}});

                await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.{{status}});
            }
            """;
    }

    private static string OtherTenant(Message message) =>
        message.IsAboutOne
            ? $$"""
                [Test]
                public async Task {{message.Name}}_OfAnotherTenant_IsNotFound()
                {
                    var id = await app.New{{message.Aggregate.Name}}Async(await app.NewTenantAsync());
                    using var client = app.HttpFor(await app.NewTenantAsync(), Permission);

                    using var response = await CallAsync(client, id);

                    await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
                }
                """
            : string.Empty;

    private static string Call(Message message)
    {
        var aggregate = message.Aggregate;
        var route = Route(message)[1..].Replace($"{{{aggregate.IdVariable}}}", "{id.Value}", StringComparison.Ordinal);
        var uri = $"new Uri({(message.IsAboutOne ? "$" : string.Empty)}\"{route}\", UriKind.Relative)";
        var parameter = message.IsAboutOne ? $", {aggregate.Id} id" : string.Empty;
        var fields = message.Body.Select(field => $"{field.Json} = {field.Sample}");
        var call = message switch
        {
            { IsQuery: true } => $"client.GetAsync({uri})",
            { Creates: true, Body.Count: 0 } => $"client.PostOnceAsync(\"{route}\")",
            { Creates: true } => $$"""client.PostOnceAsync("{{route}}", new { {{string.Join(", ", fields)}} })""",
            { Body.Count: 0 } => $"client.PostAsync({uri}, content: null)",
            _ => $$"""client.PostAsJsonAsync({{uri}}, new { {{string.Join(", ", fields)}} })""",
        };
        return $"private static Task<HttpResponseMessage> CallAsync(HttpClient client{parameter}) => {call};";
    }

    private static string Target(Message message) =>
        message.IsAboutOne ? $"{message.Aggregate.Id} {message.Aggregate.IdVariable}" : string.Empty;

    private static IEnumerable<string> Owners(Message message) =>
        message
            .Fields.Where(field => field.Kind != FieldKind.Plain || field.Namespace is not null)
            .Select(field => field.Namespace!);
}
