namespace Frappe.Cli.Scaffolding;

/// <summary>Creates a query that reads a numbered page with the total, sorted by name or by creation.</summary>
internal static class NumberedListQueryGenerator
{
    public static void Generate(Workspace files, Aggregate aggregate, string name)
    {
        Application(files, aggregate, name);
        Service(files, aggregate, name);
        Endpoint(files, aggregate, name);
        Fake(files, aggregate, name);
        UnitTests(files, aggregate, name);
        ListQueryGenerator.IntegrationTests(files, aggregate, name);
        PagingTests(files, aggregate, name);
    }

    private static void Application(Workspace files, Aggregate aggregate, string name)
    {
        var folder = Path.Combine(aggregate.Module.Application, aggregate.Plural, name);
        var space = ListQueryGenerator.Space(aggregate, name);
        var summary = ListQueryGenerator.Summary(aggregate, name);
        files.Create(
            Path.Combine(folder, name + ".cs"),
            CodeFile.Write(
                space,
                [Namespaces.Abstractions, Namespaces.Authorization, Namespaces.Paging, Namespaces.Primitives],
                $"""
                [Permission("{aggregate.Contract}.view")]
                internal sealed record {name}(OffsetRequest Page, SortField Order) : IQuery<Result<OffsetPage<{summary}>>>;
                """
            )
        );
        files.Create(
            Path.Combine(folder, summary + ".cs"),
            CodeFile.Write(space, [], $"internal sealed record {summary}(Guid Id, string Name);")
        );
        files.Create(
            Path.Combine(folder, $"I{name}QueryService.cs"),
            CodeFile.Write(
                space,
                [Namespaces.Paging],
                $$"""
                internal interface I{{name}}QueryService
                {
                    /// <summary>At most <paramref name="take"/> in <paramref name="order"/>, after the first <paramref name="skip"/>.</summary>
                    Task<IReadOnlyList<{{summary}}>> ListAsync(SortField order, int skip, int take, CancellationToken cancellationToken);

                    /// <summary>How many there are, on every page.</summary>
                    Task<long> CountAsync(CancellationToken cancellationToken);
                }
                """
            )
        );
        files.Create(
            Path.Combine(folder, name + "Handler.cs"),
            CodeFile.Write(
                space,
                [Namespaces.Abstractions, Namespaces.Paging, Namespaces.Primitives],
                $$"""
                internal sealed class {{name}}Handler(I{{name}}QueryService {{aggregate.Many}})
                    : IQueryHandler<{{name}}, Result<OffsetPage<{{summary}}>>>
                {
                    public async ValueTask<Result<OffsetPage<{{summary}}>>> Handle({{name}} query, CancellationToken cancellationToken)
                    {
                        var total = await {{aggregate.Many}}.CountAsync(cancellationToken);
                        var fetched = await {{aggregate.Many}}.ListAsync(query.Order, query.Page.Skip, query.Page.PageSize, cancellationToken);
                        return OffsetPage.From(fetched, query.Page, total);
                    }
                }
                """
            )
        );
    }

    private static void Service(Workspace files, Aggregate aggregate, string name)
    {
        var module = aggregate.Module;
        var summary = ListQueryGenerator.Summary(aggregate, name);
        files.Create(
            Path.Combine(module.Infrastructure, "Persistence", aggregate.Plural, name + "QueryService.cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.Infrastructure.Persistence.{aggregate.Plural}",
                [
                    ListQueryGenerator.Space(aggregate, name),
                    aggregate.Namespace("Domain"),
                    Namespaces.EntityFramework,
                    Namespaces.Paging,
                ],
                $$"""
                /// <summary>
                /// An offset query: the database reads and drops every row before the page, so it fits lists that stay small.
                /// The id breaks ties: without it, rows that sort the same could change places between two pages.
                /// </summary>
                internal sealed class {{name}}QueryService({{module.Name}}DbContext context) : I{{name}}QueryService
                {
                    public async Task<IReadOnlyList<{{summary}}>> ListAsync(SortField order, int skip, int take, CancellationToken cancellationToken)
                    {
                        var matching = Matching();
                        // Ids are UUIDv7, so the id order is the creation order.
                        var ordered = order switch
                        {
                            { Name: "name", Descending: false } => matching.OrderBy(one => one.Name),
                            { Name: "name" } => matching.OrderByDescending(one => one.Name),
                            { Name: "createdAt", Descending: false } => matching.OrderBy(one => one.Id),
                            { Name: "createdAt" } => matching.OrderByDescending(one => one.Id),
                            _ => throw new ArgumentOutOfRangeException(nameof(order), order.Name, "The list does not sort by it."),
                        };
                        return await ordered
                            .ThenBy(one => one.Id)
                            .Skip(skip)
                            .Take(take)
                            .Select(one => new {{summary}}(one.Id.Value, one.Name.Value))
                            .ToListAsync(cancellationToken);
                    }

                    public Task<long> CountAsync(CancellationToken cancellationToken) => Matching().LongCountAsync(cancellationToken);

                    /// <summary>The one place to filter, so the total always counts what the pages show.</summary>
                    private IQueryable<{{aggregate.Name}}> Matching() => context.{{aggregate.Plural}}.AsNoTracking();
                }
                """
            )
        );
    }

    private static void Endpoint(Workspace files, Aggregate aggregate, string name)
    {
        var space = ListQueryGenerator.Space(aggregate, name);
        var page = $"OffsetPage<{ListQueryGenerator.Summary(aggregate, name)}>";
        files.Create(
            Path.Combine(aggregate.Module.Presentation, aggregate.Plural, name, name + "Endpoint.cs"),
            CodeFile.Write(
                $"{aggregate.Namespace("Presentation")}.{name}",
                [.. Namespaces.Endpoint, Namespaces.Paging, space, $"Query = {space}.{name}"],
                $$"""
                internal sealed class {{name}}Endpoint : IEndpoint
                {
                    /// <summary>The fields this list sorts by; the first is the default order.</summary>
                    private static readonly string[] SortableBy = ["name", "createdAt"];

                    public void Map(IEndpointRouteBuilder app) =>
                        app.MapGet(
                            "/{{aggregate.Route}}{{ListQueryGenerator.Below(aggregate, name)}}",
                            async Task<Results<Ok<{{page}}>, ValidationProblem, ProblemHttpResult>> (
                                string? sort,
                                int? page,
                                int? pageSize,
                                IQueryHandler<Query, Result<{{page}}>> handler,
                                CancellationToken cancellationToken
                            ) =>
                            {
                                var v = new RequestValidator();
                                var order = v.Query(SortField.ParseOne(sort, SortableBy));
                                var number = v.Query(OffsetRequest.Create(page, pageSize));
                                var query = v.Build(() => new Query(number, order));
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
        var summary = ListQueryGenerator.Summary(aggregate, name);
        files.Create(
            Path.Combine(aggregate.Module.UnitTests, "Fakes", $"Fake{name}QueryService.cs"),
            CodeFile.Write(
                $"Frappe.{aggregate.Module.Name}.UnitTests.Fakes",
                [ListQueryGenerator.Space(aggregate, name), Namespaces.Paging],
                $$"""
                /// <summary>Keeps the order it was given: sorting is the database's work, and its test is the integration one.</summary>
                internal sealed class Fake{{name}}QueryService(params {{summary}}[] stored) : I{{name}}QueryService
                {
                    public Task<IReadOnlyList<{{summary}}>> ListAsync(SortField order, int skip, int take, CancellationToken cancellationToken) =>
                        Task.FromResult<IReadOnlyList<{{summary}}>>([.. stored.Skip(skip).Take(take)]);

                    public Task<long> CountAsync(CancellationToken cancellationToken) => Task.FromResult<long>(stored.Length);
                }
                """
            )
        );
    }

    private static void UnitTests(Workspace files, Aggregate aggregate, string name)
    {
        var tests = $"Frappe.{aggregate.Module.Name}.UnitTests";
        var summary = ListQueryGenerator.Summary(aggregate, name);
        files.Create(
            Path.Combine(aggregate.Module.UnitTests, aggregate.Plural, name + "HandlerTests.cs"),
            CodeFile.Write(
                $"{tests}.{aggregate.Plural}",
                [ListQueryGenerator.Space(aggregate, name), $"{tests}.Fakes", Namespaces.Paging],
                $$"""
                public sealed class {{name}}HandlerTests
                {
                    [Test]
                    public async Task {{name}}_IsReadByPageNumber_AndSaysTheTotal()
                    {
                        {{summary}}[] stored = [New("A"), New("B"), New("C")];
                        var handler = new {{name}}Handler(new Fake{{name}}QueryService(stored));
                        var order = SortField.ParseOne(null, ["name"]).Value;

                        var second = await handler.Handle(new(OffsetRequest.Create(2, 2).Value, order), CancellationToken.None);

                        await Assert.That(second.Value.Items).IsEquivalentTo(stored[2..]);
                        await Assert.That(second.Value.Total).IsEqualTo(3);
                    }

                    private static {{summary}} New(string name) => new(Guid.CreateVersion7(), name);
                }
                """
            )
        );
    }

    private static void PagingTests(Workspace files, Aggregate aggregate, string name)
    {
        var module = aggregate.Module;
        files.Create(
            Path.Combine(module.IntegrationTests, aggregate.Plural, name + "PagingTests.cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.IntegrationTests.{aggregate.Plural}",
                ["System.Text.Json"],
                $$"""
                [ClassDataSource<{{module.Name}}App>(Shared = SharedType.PerTestSession)]
                public sealed class {{name}}PagingTests({{module.Name}}App app)
                {
                    [Test]
                    [Arguments("name", "A,B,C")]
                    [Arguments("-name", "C,B,A")]
                    [Arguments("createdAt", "B,C,A")]
                    [Arguments("-createdAt", "A,C,B")]
                    public async Task {{name}}_SortsBothWays_AcrossPages_AndSaysTheTotal(string sort, string expected)
                    {
                        var tenant = await app.NewTenantAsync();
                        foreach (var name in (string[])["B", "C", "A"])
                            await app.New{{aggregate.Name}}Async(tenant, name);

                        using var client = app.HttpFor(tenant, "{{aggregate.Contract}}.view");
                        List<string> names = [];
                        List<long> totals = [];
                        for (var number = 1; number <= 2; number++)
                        {
                            var page = await client.GetFromJsonAsync<JsonElement>(
                                new Uri($"{{aggregate.Route}}{{ListQueryGenerator.Below(
                    aggregate,
                    name
                )}}?sort={sort}&page={number}&pageSize=2", UriKind.Relative)
                            );
                            names.AddRange(page.GetProperty("items").EnumerateArray().Select(one => one.GetProperty("name").GetString()!));
                            totals.Add(page.GetProperty("total").GetInt64());
                        }

                        await Assert.That(string.Join(',', names)).IsEqualTo(expected);
                        await Assert.That(totals).IsEquivalentTo([3L, 3L]);
                    }
                }
                """
            )
        );
    }
}
