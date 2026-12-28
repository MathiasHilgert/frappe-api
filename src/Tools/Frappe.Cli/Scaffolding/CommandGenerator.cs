namespace Frappe.Cli.Scaffolding;

/// <summary>
/// Creates a command with its handler and tests. The first command of an aggregate creates the aggregate too; every
/// other one changes an aggregate that exists.
/// </summary>
internal static class CommandGenerator
{
    public static void Generate(Workspace files, UseCase useCase, bool isSystem, string? noun)
    {
        if (isSystem && noun is not null)
            throw new InvalidOperationException(
                $"{useCase.Name} has no route when only the platform runs it: drop --noun."
            );

        var aggregate = useCase.Aggregate;
        var creates = !aggregate.Exists;
        if (creates && isSystem)
            throw new InvalidOperationException(
                $"The first command of {aggregate.Name} is the one a caller creates it with: drop --system."
            );

        if (creates)
        {
            AggregateGenerator.Generate(files, useCase);
            Creation(files, useCase);
            CreationTests(files, useCase);
        }
        else
        {
            AddToAggregate(files, useCase);
            Change(files, useCase, isSystem);
            ChangeTests(files, useCase);
        }

        if (!isSystem)
        {
            var message = Message.Read(files, aggregate, MessageFile(useCase), useCase.Name);
            EndpointGenerator.Generate(files, message with { Noun = noun });
        }
    }

    /// <summary>Gives an aggregate a method that does what the use case says, and the event that says it happened.</summary>
    public static void AddToAggregate(Workspace files, UseCase useCase)
    {
        var (aggregate, name) = (useCase.Aggregate, useCase.Aggregate.Name);
        var domain = aggregate.Namespace("Domain");
        files.Create(
            Path.Combine(aggregate.Module.Domain, aggregate.Plural, "Events", useCase.Event + ".cs"),
            CodeFile.Write(
                $"{domain}.Events",
                [Namespaces.Domain],
                $$"""
                [Metric("{{useCase.EventName}}")]
                internal sealed record {{useCase.Event}}({{aggregate.Id}} {{aggregate.Id}}, DateTimeOffset {{useCase.Moment}}) : IDomainEvent;
                """
            )
        );
        files.Change(aggregate.File, code =>
        {
            code = CodeFile.AddProperty(
                code,
                name,
                $$"""public DateTimeOffset? {{useCase.Moment}} { get; private set; }"""
            );
            code = CodeFile.AddMethod(
                code,
                name,
                $$"""
                public Result {{useCase.Verb}}(DateTimeOffset now)
                    {
                        {{useCase.Moment}} = now;
                        Raise(new {{useCase.Event}}(Id, now));
                        return Result.Success;
                    }
                """
            );
            return CodeFile.AddUsing(CodeFile.AddUsing(code, $"{domain}.Events"), Namespaces.Primitives);
        });
        AuditTextFiles.AddField(files, aggregate.Module, name, useCase.Moment);
    }

    private static string MessageFile(UseCase useCase) =>
        Path.Combine(useCase.Folder(useCase.Aggregate.Module.Application), useCase.Name + ".cs");

    private static void Creation(Workspace files, UseCase useCase)
    {
        var aggregate = useCase.Aggregate;
        var domain = aggregate.Namespace("Domain");
        AuditTextFiles.AddAction(files, aggregate.Module, useCase.Name);
        files.Create(
            MessageFile(useCase),
            CodeFile.Write(
                useCase.Namespace("Application"),
                [Namespaces.Abstractions, Namespaces.Authorization, Namespaces.Primitives, domain],
                $"""
                [Permission("{useCase.Permission}")]
                internal sealed record {useCase.Name}({aggregate.Name}Name Name) : ICommand<Result<{aggregate.Id}>>;
                """
            )
        );
        files.Create(
            Path.Combine(useCase.Folder(aggregate.Module.Application), useCase.Name + "Handler.cs"),
            CodeFile.Write(
                useCase.Namespace("Application"),
                [Namespaces.Abstractions, Namespaces.Primitives, Ports(aggregate), domain],
                $$"""
                internal sealed class {{useCase.Name}}Handler({{aggregate.Repository}} {{aggregate.Many}}, TimeProvider time)
                    : ICommandHandler<{{useCase.Name}}, Result<{{aggregate.Id}}>>
                {
                    public ValueTask<Result<{{aggregate.Id}}>> Handle({{useCase.Name}} command, CancellationToken cancellationToken)
                    {
                        var {{aggregate.One}} = {{aggregate.Name}}.{{useCase.Verb}}(command.Name, time.GetUtcNow());
                        if ({{aggregate.One}}.IsFailure)
                            return ValueTask.FromResult<Result<{{aggregate.Id}}>>({{aggregate.One}}.Error);

                        {{aggregate.Many}}.Add({{aggregate.One}}.Value);
                        return ValueTask.FromResult<Result<{{aggregate.Id}}>>({{aggregate.One}}.Value.Id);
                    }
                }
                """
            )
        );
    }

    private static void Change(Workspace files, UseCase useCase, bool isSystem)
    {
        var aggregate = useCase.Aggregate;
        var domain = aggregate.Namespace("Domain");
        AuditTextFiles.AddAction(files, aggregate.Module, useCase.Name);
        var access = isSystem ? "[System]" : $"[Permission(\"{useCase.Permission}\")]";
        files.Create(
            MessageFile(useCase),
            CodeFile.Write(
                useCase.Namespace("Application"),
                [Namespaces.Abstractions, Namespaces.Authorization, Namespaces.Primitives, domain],
                $"""
                {access}
                internal sealed record {useCase.Name}({aggregate.Id} {aggregate.Id}) : ICommand<Result>;
                """
            )
        );
        files.Create(
            Path.Combine(useCase.Folder(aggregate.Module.Application), useCase.Name + "Handler.cs"),
            CodeFile.Write(
                useCase.Namespace("Application"),
                [Namespaces.Abstractions, Namespaces.Primitives, Ports(aggregate), domain],
                $$"""
                internal sealed class {{useCase.Name}}Handler({{aggregate.Repository}} {{aggregate.Many}}, TimeProvider time)
                    : ICommandHandler<{{useCase.Name}}, Result>
                {
                    public async ValueTask<Result> Handle({{useCase.Name}} command, CancellationToken cancellationToken)
                    {
                        var {{aggregate.One}} = await {{aggregate.Many}}.GetAsync(command.{{aggregate.Id}}, cancellationToken);
                        if ({{aggregate.One}} is null)
                            return {{aggregate.Errors}}.NotFound(command.{{aggregate.Id}});

                        return {{aggregate.One}}.{{useCase.Verb}}(time.GetUtcNow());
                    }
                }
                """
            )
        );
    }

    private static void CreationTests(Workspace files, UseCase useCase)
    {
        var aggregate = useCase.Aggregate;
        var name = aggregate.Name;
        var domain = aggregate.Namespace("Domain");
        files.Create(
            TestFile(useCase),
            CodeFile.Write(
                TestNamespace(aggregate),
                TestUsings(useCase).Where(used => !string.Equals(used, domain, StringComparison.Ordinal)),
                $$"""
                public sealed class {{useCase.Name}}HandlerTests
                {
                    [Test]
                    public async Task {{useCase.Name}}_AddsIt_AndAnswersItsId()
                    {
                        var {{aggregate.Many}} = new Fake{{name}}Repository();
                        var handler = new {{useCase.Name}}Handler({{aggregate.Many}}, new FakeTimeProvider({{name}}Builder.Now));

                        var result = await handler.Handle(new({{name}}Builder.Name("First")), CancellationToken.None);

                        var added = {{aggregate.Many}}.Added.Single();
                        await Assert.That(added.Id).IsEqualTo(result.Value);
                        await Assert
                            .That(((IAggregateRoot)added).DomainEvents.Single())
                            .IsEqualTo(new {{useCase.Event}}(added.Id, added.Name, {{name}}Builder.Now));
                    }
                }
                """
            )
        );
    }

    private static void ChangeTests(Workspace files, UseCase useCase)
    {
        var aggregate = useCase.Aggregate;
        var name = aggregate.Name;
        files.Create(
            TestFile(useCase),
            CodeFile.Write(
                TestNamespace(aggregate),
                TestUsings(useCase),
                $$"""
                public sealed class {{useCase.Name}}HandlerTests
                {
                    [Test]
                    public async Task {{useCase.Name}}_ChangesIt_AndSaysSo()
                    {
                        var {{aggregate.One}} = new {{name}}Builder().Build();
                        var handler = new {{useCase.Name}}Handler(
                            new Fake{{name}}Repository({{aggregate.One}}),
                            new FakeTimeProvider({{name}}Builder.Now)
                        );

                        var result = await handler.Handle(new({{aggregate.One}}.Id), CancellationToken.None);

                        await Assert.That(result.IsSuccess).IsTrue();
                        await Assert.That({{aggregate.One}}.{{useCase.Moment}}).IsEqualTo({{name}}Builder.Now);
                        await Assert
                            .That(((IAggregateRoot){{aggregate.One}}).DomainEvents.Single())
                            .IsEqualTo(new {{useCase.Event}}({{aggregate.One}}.Id, {{name}}Builder.Now));
                    }

                    [Test]
                    public async Task {{useCase.Name}}_ThatDoesNotExist_IsNotFound()
                    {
                        var handler = new {{useCase.Name}}Handler(new Fake{{name}}Repository(), new FakeTimeProvider());

                        var result = await handler.Handle(new({{aggregate.Id}}.New()), CancellationToken.None);

                        await Assert.That(result.Error.Code).IsEqualTo({{aggregate.Errors}}.NotFoundCode);
                    }
                }
                """
            )
        );
    }

    private static string Ports(Aggregate aggregate) => $"Frappe.{aggregate.Module.Name}.Application.Ports";

    private static string TestNamespace(Aggregate aggregate) =>
        $"Frappe.{aggregate.Module.Name}.UnitTests.{aggregate.Plural}";

    private static string TestFile(UseCase useCase) =>
        Path.Combine(useCase.Aggregate.Module.UnitTests, useCase.Aggregate.Plural, useCase.Name + "HandlerTests.cs");

    private static string[] TestUsings(UseCase useCase)
    {
        var aggregate = useCase.Aggregate;
        var tests = $"Frappe.{aggregate.Module.Name}.UnitTests";
        var domain = aggregate.Namespace("Domain");
        return
        [
            useCase.Namespace("Application"),
            domain,
            $"{domain}.Events",
            $"{tests}.Builders",
            $"{tests}.Fakes",
            Namespaces.Domain,
            Namespaces.FakeTime,
        ];
    }
}
