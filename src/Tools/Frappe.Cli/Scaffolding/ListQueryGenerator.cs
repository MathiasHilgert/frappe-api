namespace Frappe.Cli.Scaffolding;

/// <summary>Creates a query that reads a page: a cursor over the creation order, which the ids already carry.</summary>
internal static class ListQueryGenerator
{
    public static void Generate(Workspace files, Aggregate aggregate, string name)
    {
        Application(files, aggregate, name);
        Service(files, aggregate, name);
        Endpoint(files, aggregate, name);
        Fake(files, aggregate, name);
        UnitTests(files, aggregate, name);
        IntegrationTests(files, aggregate, name);
    }

    internal static string Summary(Aggregate aggregate, string name) =>
        string.Equals(name, "List" + aggregate.Plural, StringComparison.Ordinal)
            ? aggregate.Name + "Summary"
            : name["List".Length..] + "Item";

    internal static string Space(Aggregate aggregate, string name) => $"{aggregate.Namespace("Application")}.{name}";

    /// <summary><c>ListOrders</c> is the list itself; <c>ListOpenOrders</c> is <c>/open</c> below it.</summary>
    internal static string Below(Aggregate aggregate, string name)
    {
        var rest = name["List".Length..].Replace(aggregate.Plural, string.Empty, StringComparison.Ordinal);
        return rest.Length == 0 ? string.Empty : "/" + Words.Kebab(rest);
    }

    internal static void IntegrationTests(Workspace files, Aggregate aggregate, string name)
    {
        var module = aggregate.Module;
        files.Create(
            Path.Combine(module.IntegrationTests, aggregate.Plural, name + "EndpointTests.cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.IntegrationTests.{aggregate.Plural}",
                ["System.Net", "System.Text.Json"],
                $$"""
                [ClassDataSource<{{module.Name}}App>(Shared = SharedType.PerTestSession)]
                public sealed class {{name}}EndpointTests({{module.Name}}App app)
                {
                    private const string Permission = "{{aggregate.Contract}}.view";

                    private static readonly Uri Route = new("{{aggregate.Route}}{{Below(
                    aggregate,
                    name
                )}}", UriKind.Relative);

                    [Test]
                    public async Task {{name}}_ShowsTheTenantItsOwn_AndNobodyElses()
                    {
                        var tenant = await app.NewTenantAsync();
                        await app.New{{aggregate.Name}}Async(tenant, "Mine");
                        await app.New{{aggregate.Name}}Async(await app.NewTenantAsync(), "Theirs");
                        using var client = app.HttpFor(tenant, Permission);

                        var page = await client.GetFromJsonAsync<JsonElement>(Route);

                        var names = page.GetProperty("items").EnumerateArray().Select(one => one.GetProperty("name").GetString()!);
                        await Assert.That(names.ToArray()).IsEquivalentTo(["Mine"]);
                    }

                    [Test]
                    public async Task {{name}}_WithoutItsPermission_IsForbidden()
                    {
                        using var client = app.HttpFor(await app.NewTenantAsync());

                        using var response = await client.GetAsync(Route);

                        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
                    }
                }
                """
            )
        );
    }

    private static void Application(Workspace files, Aggregate aggregate, string name)
    {
        var folder = Path.Combine(aggregate.Module.Application, aggregate.Plural, name);
        var summary = Summary(aggregate, name);
        files.Create(
            Path.Combine(folder, name + ".cs"),
            CodeFile.Write(
                Space(aggregate, name),
                [Namespaces.Abstractions, Namespaces.Authorization, Namespaces.Paging, Namespaces.Primitives],
                $"""
                [Permission("{aggregate.Contract}.view")]
                internal sealed record {name}(PageRequest Page, bool NewestFirst) : IQuery<Result<CursorPage<{summary}>>>;
                """
            )
        );
        files.Create(
            Path.Combine(folder, summary + ".cs"),
            CodeFile.Write(Space(aggregate, name), [], $"internal sealed record {summary}(Guid Id, string Name);")
        );
        files.Create(
            Path.Combine(folder, $"I{name}QueryService.cs"),
            CodeFile.Write(
                Space(aggregate, name),
                [],
                $$"""
                internal interface I{{name}}QueryService
                {
                    /// <summary>At most <paramref name="take"/> in creation order, starting after <paramref name="after"/>.</summary>
                    Task<IReadOnlyList<{{summary}}>> ListAsync(Guid? after, bool newestFirst, int take, CancellationToken cancellationToken);
                }
                """
            )
        );
        files.Create(
            Path.Combine(folder, name + "Handler.cs"),
            CodeFile.Write(
                Space(aggregate, name),
                [Namespaces.Abstractions, Namespaces.Paging, Namespaces.Primitives],
                $$"""
                internal sealed class {{name}}Handler(I{{name}}QueryService {{aggregate.Many}})
                    : IQueryHandler<{{name}}, Result<CursorPage<{{summary}}>>>
                {
                    public async ValueTask<Result<CursorPage<{{summary}}>>> Handle({{name}} query, CancellationToken cancellationToken)
                    {
                        var fetched = await {{aggregate.Many}}.ListAsync(query.Page.After, query.NewestFirst, query.Page.Fetch, cancellationToken);
                        return CursorPage.From(fetched, query.Page, one => one.Id);
                    }
                }
                """
            )
        );
    }

    private static void Service(Workspace files, Aggregate aggregate, string name)
    {
        var module = aggregate.Module;
        var summary = Summary(aggregate, name);
        var table = $"{module.Schema}.{aggregate.Table}";
        files.Create(
            Path.Combine(module.Infrastructure, "Persistence", aggregate.Plural, name + "QueryService.cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.Infrastructure.Persistence.{aggregate.Plural}",
                [Space(aggregate, name), Namespaces.EntityFramework],
                $$""""
                /// <summary>
                /// A keyset query: ids are UUIDv7, so the id order is the creation order and "after this id" is one index seek.
                /// Row-level security scopes it to the tenant of the unit of work.
                /// </summary>
                internal sealed class {{name}}QueryService({{module.Name}}DbContext context) : I{{name}}QueryService
                {
                    public async Task<IReadOnlyList<{{summary}}>> ListAsync(Guid? after, bool newestFirst, int take, CancellationToken cancellationToken)
                    {
                        IQueryable<Row> rows;
                        if (newestFirst)
                        {
                            rows = context.Database.SqlQuery<Row>(
                                $"""
                                SELECT id, name FROM {{table}}
                                WHERE {after}::uuid IS NULL OR id < {after}
                                ORDER BY id DESC LIMIT {take}
                                """
                            );
                        }
                        else
                        {
                            rows = context.Database.SqlQuery<Row>(
                                $"""
                                SELECT id, name FROM {{table}}
                                WHERE {after}::uuid IS NULL OR id > {after}
                                ORDER BY id LIMIT {take}
                                """
                            );
                        }

                        return await rows.Select(row => new {{summary}}(row.Id, row.Name)).ToListAsync(cancellationToken);
                    }

                    private sealed class Row
                    {
                        public Guid Id { get; set; }

                        public string Name { get; set; } = string.Empty;
                    }
                }
                """"
            )
        );
    }

    private static void Endpoint(Workspace files, Aggregate aggregate, string name)
    {
        var page = $"CursorPage<{Summary(aggregate, name)}>";
        files.Create(
            Path.Combine(aggregate.Module.Presentation, aggregate.Plural, name, name + "Endpoint.cs"),
            CodeFile.Write(
                $"{aggregate.Namespace("Presentation")}.{name}",
                [
                    .. Namespaces.Endpoint,
                    Namespaces.Paging,
                    Space(aggregate, name),
                    $"Query = {Space(aggregate, name)}.{name}",
                ],
                $$"""
                internal sealed class {{name}}Endpoint : IEndpoint
                {
                    /// <summary>The fields this list sorts by; the first is the default order.</summary>
                    private static readonly string[] SortableBy = ["createdAt"];

                    public void Map(IEndpointRouteBuilder app) =>
                        app.MapGet(
                            "/{{aggregate.Route}}{{Below(aggregate, name)}}",
                            async Task<Results<Ok<{{page}}>, ValidationProblem, ProblemHttpResult>> (
                                string? sort,
                                int? limit,
                                string? cursor,
                                IQueryHandler<Query, Result<{{page}}>> handler,
                                CancellationToken cancellationToken
                            ) =>
                            {
                                var v = new RequestValidator();
                                var order = v.Query(SortField.ParseOne(sort, SortableBy));
                                var page = v.Query(PageRequest.Create(limit, cursor));
                                var query = v.Build(() => new Query(page, order.Descending));
                                if (query.IsFailure)
                                    return query.ToValidationProblem();

                                var result = await handler.Handle(query.Value, cancellationToken);
                                return result.ToOk();
                            }
                        );
                }
                """
            )
        );
    }

    private static void Fake(Workspace files, Aggregate aggregate, string name)
    {
        var summary = Summary(aggregate, name);
        files.Create(
            Path.Combine(aggregate.Module.UnitTests, "Fakes", $"Fake{name}QueryService.cs"),
            CodeFile.Write(
                $"Frappe.{aggregate.Module.Name}.UnitTests.Fakes",
                [Space(aggregate, name)],
                $$"""
                internal sealed class Fake{{name}}QueryService(params {{summary}}[] stored) : I{{name}}QueryService
                {
                    public Task<IReadOnlyList<{{summary}}>> ListAsync(Guid? after, bool newestFirst, int take, CancellationToken cancellationToken)
                    {
                        var ordered = newestFirst ? stored.Reverse() : stored;
                        var rest = after is null ? ordered : ordered.SkipWhile(one => one.Id != after).Skip(1);
                        return Task.FromResult<IReadOnlyList<{{summary}}>>([.. rest.Take(take)]);
                    }
                }
                """
            )
        );
    }

    private static void UnitTests(Workspace files, Aggregate aggregate, string name)
    {
        var tests = $"Frappe.{aggregate.Module.Name}.UnitTests";
        var summary = Summary(aggregate, name);
        files.Create(
            Path.Combine(aggregate.Module.UnitTests, aggregate.Plural, name + "HandlerTests.cs"),
            CodeFile.Write(
                $"{tests}.{aggregate.Plural}",
                [Space(aggregate, name), $"{tests}.Fakes", Namespaces.Paging],
                $$"""
                public sealed class {{name}}HandlerTests
                {
                    [Test]
                    public async Task {{name}}_IsReadPageByPage_UntilTheCursorEnds()
                    {
                        {{summary}}[] stored = [New("A"), New("B"), New("C")];
                        var handler = new {{name}}Handler(new Fake{{name}}QueryService(stored));

                        var first = await handler.Handle(new(PageRequest.Create(2, null).Value, NewestFirst: false), CancellationToken.None);
                        var second = await handler.Handle(
                            new(PageRequest.Create(2, first.Value.NextCursor).Value, NewestFirst: false),
                            CancellationToken.None
                        );

                        await Assert.That(first.Value.Items).IsEquivalentTo(stored[..2]);
                        await Assert.That(second.Value.Items).IsEquivalentTo(stored[2..]);
                        await Assert.That(second.Value.NextCursor).IsNull();
                    }

                    private static {{summary}} New(string name) => new(Guid.CreateVersion7(), name);
                }
                """
            )
        );
    }
}
