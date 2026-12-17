namespace Frappe.Cli.Scaffolding;

/// <summary>
/// Publishes a domain event to other modules: the versioned contract and the publisher that maps one to the other. The
/// contract carries ids and plain values only; a value object stays inside the module.
/// </summary>
internal static class EventGenerator
{
    /// <summary>Creates the contract, its publisher and the test of the mapping.</summary>
    /// <returns>The fields the contract leaves out.</returns>
    public static IReadOnlyList<Field> Generate(Workspace files, ModuleFolder module, string name)
    {
        var (aggregate, path) = Locate(files, module, name);
        var code = files.Read(path);
        var fields = Field.Of(files, module, code, name);
        var shared = fields.Where(IsShared).ToList();
        var contract = name + "V1";
        var fact = Words.Snake(name[aggregate.Name.Length..]);
        files.Create(
            Path.Combine(module.Contracts, "Events", contract + ".cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.Contracts.Events",
                [Namespaces.Contracts],
                $"""
                /// <summary>{Words.Sentence(name)[..1].ToUpperInvariant()}{Words.Sentence(name)[
                    1..
                ]}. A fact: every one of them is processed.</summary>
                [Event("{aggregate.Contract}.{fact}")]
                public sealed record {contract}({string.Join(
                    ", ",
                    shared.Select(field => $"{field.Primitive} {field.Name}")
                )}) : IIntegrationEvent;
                """
            )
        );
        var values = shared.Select(field =>
            $"domainEvent.{field.Name}{(field.Kind == FieldKind.Id ? ".Value" : string.Empty)}"
        );
        var folder = Home(files, aggregate, name);
        var space = $"{aggregate.Namespace("Application")}.{Path.GetFileName(folder)}";
        files.Create(
            Path.Combine(folder, name + "Publisher.cs"),
            CodeFile.Write(
                space,
                [Namespaces.Messages, $"Frappe.{module.Name}.Contracts.Events", CodeFile.NamespaceOf(code)],
                $$"""
                internal sealed class {{name}}Publisher : IPublisher<{{name}}, {{contract}}>
                {
                    public {{contract}} Map({{name}} domainEvent) => new({{string.Join(", ", values)}});
                }
                """
            )
        );
        Tests(files, aggregate, name, space, fields, shared);
        return [.. fields.Except(shared)];
    }

    /// <summary>The aggregate that raises a domain event, and the file of the event.</summary>
    public static (Aggregate Aggregate, string Path) Locate(Workspace files, ModuleFolder module, string name)
    {
        if (files.Find(module.Domain, name + ".cs") is not [var path, ..])
            throw new InvalidOperationException(
                $"{module.Name} has no domain event {name}. The command that raises it creates it: `frappe new command`."
            );

        var plural = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)!)!);
        var aggregate = Directory
            .EnumerateFiles(Path.Combine(module.Domain, plural), "*.cs")
            .Select(file => new Aggregate(module, Path.GetFileNameWithoutExtension(file)))
            .FirstOrDefault(one =>
                string.Equals(one.Plural, plural, StringComparison.Ordinal)
                && name.StartsWith(one.Name, StringComparison.Ordinal)
            )
            ?? throw new InvalidOperationException($"The domain event {name} must live in Domain/<Aggregates>/Events.");
        return (aggregate, path);
    }

    private static bool IsShared(Field field) =>
        field.Kind == FieldKind.Id || (field.Kind == FieldKind.Plain && field.Namespace is null);

    /// <summary>The folder of the use case that raises the event, or one of its own when the names do not tell.</summary>
    private static string Home(Workspace files, Aggregate aggregate, string name)
    {
        var folder = Path.Combine(aggregate.Module.Application, aggregate.Plural);
        var raises = Directory
            .EnumerateDirectories(folder)
            .Select(one => Path.GetFileName(one))
            .FirstOrDefault(useCase =>
                files
                    .Find(Path.Combine(aggregate.Module.Application, aggregate.Plural, useCase), useCase + "Handler.cs")
                    .Any(_ => RaisedBy(aggregate, useCase, name))
            );
        return Path.Combine(folder, raises ?? "Publish" + name);
    }

    private static bool RaisedBy(Aggregate aggregate, string useCase, string name) =>
        !string.Equals(useCase, aggregate.Name, StringComparison.Ordinal)
        && string.Equals(UseCase.Of(aggregate, useCase).Event, name, StringComparison.Ordinal);

    private static void Tests(
        Workspace files,
        Aggregate aggregate,
        string name,
        string space,
        IReadOnlyList<Field> fields,
        IReadOnlyList<Field> shared
    )
    {
        var domain = aggregate.Namespace("Domain");
        var mapped = shared.Select(field =>
            $"happened.{field.Name}{(field.Kind == FieldKind.Id ? ".Value" : string.Empty)}"
        );
        files.Create(
            Path.Combine(aggregate.Module.UnitTests, aggregate.Plural, name + "PublisherTests.cs"),
            CodeFile.Write(
                $"Frappe.{aggregate.Module.Name}.UnitTests.{aggregate.Plural}",
                [
                    space,
                    $"Frappe.{aggregate.Module.Name}.Contracts.Events",
                    domain,
                    $"{domain}.Events",
                    .. fields.Select(field => field.Namespace).OfType<string>(),
                ],
                $$"""
                public sealed class {{name}}PublisherTests
                {
                    [Test]
                    public async Task {{name}}_IsPublishedWithPlainValues()
                    {
                        var happened = new {{name}}({{string.Join(", ", fields.Select(field => field.Typed))}});

                        var published = new {{name}}Publisher().Map(happened);

                        await Assert.That(published).IsEqualTo(new {{name}}V1({{string.Join(", ", mapped)}}));
                    }
                }
                """
            )
        );
    }
}
