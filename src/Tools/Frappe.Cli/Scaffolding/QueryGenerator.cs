namespace Frappe.Cli.Scaffolding;

/// <summary>
/// Creates a query: it reads through a service of its own, never through the repository, and answers a record made for
/// its caller. A name that starts with List gives a page of them.
/// </summary>
internal static class QueryGenerator
{
    public static void Generate(Workspace files, Aggregate aggregate, string name, Paging paging)
    {
        if (
            !Words.IsPascal(name)
            || !(
                name.Contains(aggregate.Name, StringComparison.Ordinal)
                || name.Contains(aggregate.Plural, StringComparison.Ordinal)
            )
        )
            throw new InvalidOperationException(
                $"A query names what it reads: Get{aggregate.Name} or List{aggregate.Plural}."
            );
        if (!CodeFile.HasMember(files.Read(aggregate.File), aggregate.Name, "Name"))
            throw new InvalidOperationException(
                $"{aggregate.Name} has no Name to show. Copy GetWidget, in tests/Reference/Widgets."
            );

        if (name.StartsWith("List", StringComparison.Ordinal))
        {
            if (paging == Paging.Offset)
                NumberedListQueryGenerator.Generate(files, aggregate, name);
            else
                ListQueryGenerator.Generate(files, aggregate, name);
            AuditTextFiles.AddAction(files, aggregate.Module, name);
            return;
        }

        if (!name.StartsWith("Get", StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"'{name}' must start with Get, to read one, or with List, to read a page."
            );

        if (paging == Paging.Offset)
            throw new InvalidOperationException(
                $"'{name}' reads one, so it has no pages. Only a List query takes --paging."
            );

        AuditTextFiles.AddAction(files, aggregate.Module, name);
        Application(files, aggregate, name);
        Service(files, aggregate, name);
        Fake(files, aggregate, name);
        Tests(files, aggregate, name);
        var message = Path.Combine(aggregate.Module.Application, aggregate.Plural, name, name + ".cs");
        EndpointGenerator.Generate(files, Message.Read(files, aggregate, message, name));
    }

    private static string Response(string name) => name["Get".Length..] + "Response";

    private static void Application(Workspace files, Aggregate aggregate, string name)
    {
        var folder = Path.Combine(aggregate.Module.Application, aggregate.Plural, name);
        var space = $"{aggregate.Namespace("Application")}.{name}";
        var domain = aggregate.Namespace("Domain");
        var response = Response(name);
        files.Create(
            Path.Combine(folder, name + ".cs"),
            CodeFile.Write(
                space,
                [Namespaces.Abstractions, Namespaces.Authorization, Namespaces.Primitives, domain],
                $"""
                [Permission("{aggregate.Contract}.view")]
                internal sealed record {name}({aggregate.Id} {aggregate.Id}) : IQuery<Result<{response}>>;
                """
            )
        );
        files.Create(
            Path.Combine(folder, response + ".cs"),
            CodeFile.Write(
                space,
                [Namespaces.Abstractions],
                $"internal sealed record {response}(Guid Id, string Name, long Version) : IVersioned;"
            )
        );
        files.Create(
            Path.Combine(folder, $"I{name}QueryService.cs"),
            CodeFile.Write(
                space,
                [domain],
                $$"""
                internal interface I{{name}}QueryService
                {
                    Task<{{response}}?> GetAsync({{aggregate.Id}} {{aggregate.IdVariable}}, CancellationToken cancellationToken);
                }
                """
            )
        );
        files.Create(
            Path.Combine(folder, name + "Handler.cs"),
            CodeFile.Write(
                space,
                [Namespaces.Abstractions, Namespaces.Primitives, domain],
                $$"""
                internal sealed class {{name}}Handler(I{{name}}QueryService {{aggregate.Many}}) : IQueryHandler<{{name}}, Result<{{response}}>>
                {
                    public async ValueTask<Result<{{response}}>> Handle({{name}} query, CancellationToken cancellationToken)
                    {
                        var found = await {{aggregate.Many}}.GetAsync(query.{{aggregate.Id}}, cancellationToken);
                        return found is null ? {{aggregate.Errors}}.NotFound(query.{{aggregate.Id}}) : found;
                    }
                }
                """
            )
        );
    }

    private static void Service(Workspace files, Aggregate aggregate, string name)
    {
        var module = aggregate.Module;
        files.Create(
            Path.Combine(module.Infrastructure, "Persistence", aggregate.Plural, name + "QueryService.cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.Infrastructure.Persistence.{aggregate.Plural}",
                [
                    $"{aggregate.Namespace("Application")}.{name}",
                    aggregate.Namespace("Domain"),
                    Namespaces.EntityFramework,
                ],
                $$"""
                internal sealed class {{name}}QueryService({{module.Name}}DbContext context) : I{{name}}QueryService
                {
                    public Task<{{Response(
                    name
                )}}?> GetAsync({{aggregate.Id}} {{aggregate.IdVariable}}, CancellationToken cancellationToken) =>
                        context
                            .{{aggregate.Plural}}.AsNoTracking()
                            .Where({{aggregate.One}} => {{aggregate.One}}.Id == {{aggregate.IdVariable}})
                            .Select({{aggregate.One}} => new {{Response(
                    name
                )}}({{aggregate.One}}.Id.Value, {{aggregate.One}}.Name.Value, {{aggregate.One}}.Version))
                            .FirstOrDefaultAsync(cancellationToken);
                }
                """
            )
        );
    }

    private static void Fake(Workspace files, Aggregate aggregate, string name) =>
        files.Create(
            Path.Combine(aggregate.Module.UnitTests, "Fakes", $"Fake{name}QueryService.cs"),
            CodeFile.Write(
                $"Frappe.{aggregate.Module.Name}.UnitTests.Fakes",
                [$"{aggregate.Namespace("Application")}.{name}", aggregate.Namespace("Domain")],
                $$"""
                internal sealed class Fake{{name}}QueryService(params {{Response(
                    name
                )}}[] stored) : I{{name}}QueryService
                {
                    public Task<{{Response(
                    name
                )}}?> GetAsync({{aggregate.Id}} {{aggregate.IdVariable}}, CancellationToken cancellationToken) =>
                        Task.FromResult(stored.FirstOrDefault(one => one.Id == {{aggregate.IdVariable}}.Value));
                }
                """
            )
        );

    private static void Tests(Workspace files, Aggregate aggregate, string name)
    {
        var tests = $"Frappe.{aggregate.Module.Name}.UnitTests";
        files.Create(
            Path.Combine(aggregate.Module.UnitTests, aggregate.Plural, name + "HandlerTests.cs"),
            CodeFile.Write(
                $"{tests}.{aggregate.Plural}",
                [$"{aggregate.Namespace("Application")}.{name}", aggregate.Namespace("Domain"), $"{tests}.Fakes"],
                $$"""
                public sealed class {{name}}HandlerTests
                {
                    [Test]
                    public async Task {{name}}_ThatExists_AnswersIt()
                    {
                        var id = {{aggregate.Id}}.New();
                        var stored = new {{Response(name)}}(id.Value, "First", Version: 1);
                        var handler = new {{name}}Handler(new Fake{{name}}QueryService(stored));

                        var result = await handler.Handle(new(id), CancellationToken.None);

                        await Assert.That(result.Value).IsEqualTo(stored);
                    }

                    [Test]
                    public async Task {{name}}_ThatDoesNotExist_IsNotFound()
                    {
                        var handler = new {{name}}Handler(new Fake{{name}}QueryService());

                        var result = await handler.Handle(new({{aggregate.Id}}.New()), CancellationToken.None);

                        await Assert.That(result.Error.Code).IsEqualTo({{aggregate.Errors}}.NotFoundCode);
                    }
                }
                """
            )
        );
    }
}
