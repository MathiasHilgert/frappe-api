namespace Frappe.Cli.Scaffolding;

/// <summary>
/// Creates a process that outlives one transaction: a domain event starts it through a module-private message, an
/// integration event ends it, and a timeout says what happens when that event never comes.
/// </summary>
internal static class SagaGenerator
{
    /// <summary>Creates the saga, its messages, its state with the table that keeps it, and its tests.</summary>
    /// <returns>Whether a project reference was added, which changes the lock files.</returns>
    public static bool Generate(Workspace files, ModuleFolder module, string name, string startedBy, string endedBy)
    {
        var (aggregate, domainEvent) = EventGenerator.Locate(files, module, startedBy);
        var ending = IntegrationEvent.Find(files, module, endedBy);
        if (!Words.IsPascal(name))
            throw new InvalidOperationException(
                $"'{name}' is not a name in PascalCase, for example Prepare{aggregate.Name}."
            );
        if (!ending.Names(aggregate))
            throw new InvalidOperationException(
                $"{ending.Name} carries no Guid {aggregate.Id}, so the saga could not tell which one it ends."
            );
        if (
            !Field
                .Of(files, module, files.Read(domainEvent), startedBy)
                .Any(field => string.Equals(field.Name, aggregate.Id, StringComparison.Ordinal))
        )
            throw new InvalidOperationException($"{startedBy} carries no {aggregate.Id}.");

        Messages(files, aggregate, name, startedBy);
        State(files, aggregate, name);
        Saga(files, aggregate, name, ending);
        UnitTests(files, aggregate, name, ending);
        IntegrationTests(files, aggregate, name, ending);
        return SubscriberGenerator.Reference(
            files,
            ending,
            module.Application,
            module.UnitTests,
            module.IntegrationTests
        );
    }

    private static string Folder(Aggregate aggregate, string name) =>
        Path.Combine(aggregate.Module.Application, aggregate.Plural, name);

    private static string Space(Aggregate aggregate, string name) => $"{aggregate.Namespace("Application")}.{name}";

    private static void Messages(Workspace files, Aggregate aggregate, string name, string startedBy)
    {
        var folder = Folder(aggregate, name);
        var space = Space(aggregate, name);
        files.Create(
            Path.Combine(folder, name + "Requested.cs"),
            CodeFile.Write(
                space,
                [Namespaces.Abstractions, Namespaces.Messages],
                $"""
                /// <summary>Module-private: starts the process.</summary>
                [InternalMessage("{Words.Snake(name)}.requested")]
                internal sealed record {name}Requested(Guid {aggregate.Id}) : IInternalMessage;
                """
            )
        );
        files.Create(
            Path.Combine(folder, name + "TimedOut.cs"),
            CodeFile.Write(
                space,
                [Namespaces.Abstractions, Namespaces.Messages],
                $"""
                /// <summary>Module-private: the event that ends the process did not come in time.</summary>
                [InternalMessage("{Words.Snake(name)}.timed_out")]
                internal sealed record {name}TimedOut : IInternalMessage;
                """
            )
        );
        files.Create(
            Path.Combine(folder, name + "RequestedPublisher.cs"),
            CodeFile.Write(
                space,
                [Namespaces.Messages, $"{aggregate.Namespace("Domain")}.Events"],
                $$"""
                /// <summary>A domain event never starts a saga: it becomes a module-private message, and that does.</summary>
                internal sealed class {{name}}RequestedPublisher : IPublisher<{{startedBy}}, {{name}}Requested>
                {
                    public {{name}}Requested Map({{startedBy}} domainEvent) => new(domainEvent.{{aggregate.Id}}.Value);
                }
                """
            )
        );
    }

    private static void State(Workspace files, Aggregate aggregate, string name)
    {
        var module = aggregate.Module;
        files.Create(
            Path.Combine(Folder(aggregate, name), name + "Status.cs"),
            CodeFile.Write(
                Space(aggregate, name),
                [],
                $$"""
                internal enum {{name}}Status
                {
                    Waiting = 0,
                    Finished = 1,
                    TimedOut = 2,
                }
                """
            )
        );
        files.Create(
            Path.Combine(Folder(aggregate, name), name + "State.cs"),
            CodeFile.Write(
                Space(aggregate, name),
                [Namespaces.Domain, Namespaces.Sagas],
                $$"""
                [NotAudited("How far a process got. What each step changes is recorded.")]
                internal sealed class {{name}}State : SagaState
                {
                    public Guid {{aggregate.Id}} { get; set; }

                    public {{name}}Status Status { get; set; }
                }
                """
            )
        );
        files.Create(
            Path.Combine(module.Infrastructure, "Persistence", aggregate.Plural, name + "StateConfiguration.cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.Infrastructure.Persistence.{aggregate.Plural}",
                [Space(aggregate, name), Namespaces.EntityFramework, $"{Namespaces.EntityFramework}.Metadata.Builders"],
                $$"""
                internal sealed class {{name}}StateConfiguration : IEntityTypeConfiguration<{{name}}State>
                {
                    public void Configure(EntityTypeBuilder<{{name}}State> builder)
                    {
                        builder.ToTable("{{Words.Snake(name)}}_sagas");
                        builder.HasKey(state => state.Id);
                        builder.HasIndex(state => state.{{aggregate.Id}}).IsUnique();
                    }
                }
                """
            )
        );
    }

    private static void Saga(Workspace files, Aggregate aggregate, string name, IntegrationEvent ending) =>
        files.Create(
            Path.Combine(Folder(aggregate, name), name + "Saga.cs"),
            CodeFile.Write(
                Space(aggregate, name),
                [Namespaces.Sagas, Namespaces.Primitives, ending.Namespace],
                $$"""
                internal sealed class {{name}}Saga
                    : Saga<{{name}}State>,
                        IStartedBy<{{name}}Requested>,
                        IHandles<{{ending.Name}}>,
                        IHandlesTimeout<{{name}}TimedOut>
                {
                    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(30);

                    public ValueTask<Result> Handle({{name}}Requested message, SagaContext context, CancellationToken cancellationToken)
                    {
                        State.Status = {{name}}Status.Waiting;
                        context.RequestTimeout(new {{name}}TimedOut(), Deadline);
                        return ValueTask.FromResult(Result.Success);
                    }

                    public ValueTask<Result> Handle({{ending.Name}} message, SagaContext context, CancellationToken cancellationToken)
                    {
                        State.Status = {{name}}Status.Finished;
                        context.Complete();
                        return ValueTask.FromResult(Result.Success);
                    }

                    public ValueTask<Result> Timeout({{name}}TimedOut timeout, SagaContext context, CancellationToken cancellationToken)
                    {
                        State.Status = {{name}}Status.TimedOut;
                        context.Complete();
                        return ValueTask.FromResult(Result.Success);
                    }

                    protected override void Correlate(SagaCorrelation<{{name}}State> by)
                    {
                        by.Message<{{name}}Requested>(message => message.{{aggregate.Id}}).ToState(state => state.{{aggregate.Id}});
                        by.Message<{{ending.Name}}>(message => message.{{aggregate.Id}}).ToState(state => state.{{aggregate.Id}});
                    }
                }
                """
            )
        );

    private static void UnitTests(Workspace files, Aggregate aggregate, string name, IntegrationEvent ending) =>
        files.Create(
            Path.Combine(aggregate.Module.UnitTests, aggregate.Plural, name + "SagaTests.cs"),
            CodeFile.Write(
                $"Frappe.{aggregate.Module.Name}.UnitTests.{aggregate.Plural}",
                [Space(aggregate, name), ending.Namespace, Namespaces.Primitives, Namespaces.Testing + ".Sagas"],
                $$"""
                public sealed class {{name}}SagaTests
                {
                    private readonly Guid _id = Guid.CreateVersion7();
                    private readonly SagaHarness<{{name}}Saga, {{name}}State> _saga = new(_ => { });

                    [Test]
                    public async Task Start_WaitsForTheEnd_WithADeadline()
                    {
                        await SucceedsAsync(_saga.HandleAsync(new {{name}}Requested(_id)));

                        await Assert.That(_saga.State.{{aggregate.Id}}).IsEqualTo(_id);
                        await Assert.That(_saga.State.IsCompleted).IsFalse();
                        await Assert.That(_saga.Timeouts.Single().Message).IsEqualTo(new {{name}}TimedOut());
                    }

                    [Test]
                    public async Task {{ending.Fact}}_FinishesIt()
                    {
                        await SucceedsAsync(_saga.HandleAsync(new {{name}}Requested(_id)));

                        await SucceedsAsync(_saga.HandleAsync({{ending.Sample(aggregate, "_id")}}));

                        await Assert.That(_saga.State.Status).IsEqualTo({{name}}Status.Finished);
                        await Assert.That(_saga.State.IsCompleted).IsTrue();
                    }

                    [Test]
                    public async Task Timeout_EndsIt()
                    {
                        await SucceedsAsync(_saga.HandleAsync(new {{name}}Requested(_id)));

                        await SucceedsAsync(_saga.TimeoutAsync(new {{name}}TimedOut()));

                        await Assert.That(_saga.State.Status).IsEqualTo({{name}}Status.TimedOut);
                        await Assert.That(_saga.State.IsCompleted).IsTrue();
                    }

                    private static async Task SucceedsAsync(Task<Result> step) =>
                        await Assert.That((await step).IsSuccess).IsTrue();
                }
                """
            )
        );

    private static void IntegrationTests(Workspace files, Aggregate aggregate, string name, IntegrationEvent ending)
    {
        var module = aggregate.Module;
        files.Create(
            Path.Combine(module.IntegrationTests, aggregate.Plural, name + "SagaTests.cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.IntegrationTests.{aggregate.Plural}",
                [
                    Space(aggregate, name),
                    ending.Namespace,
                    Namespaces.Tenancy,
                    Namespaces.Messaging,
                    Namespaces.Testing,
                ],
                $$"""
                [ClassDataSource<{{module.Name}}App>(Shared = SharedType.PerTestSession)]
                public sealed class {{name}}SagaTests({{module.Name}}App app)
                {
                    [Test]
                    public async Task Process_IsKeptBetweenMessages_AndEndsWithItsEvent()
                    {
                        var tenant = await app.NewTenantAsync();
                        var id = Guid.CreateVersion7();

                        await app.Broker.PublishAsync(new {{name}}Requested(id), Envelope(tenant, typeof({{name}}Requested)));
                        await WaitForAsync(tenant, id, "completed_at IS NULL", "the process has started");

                        await app.Broker.PublishAsync({{ending.Sample(
                    aggregate,
                    "id"
                )}}, Envelope(tenant, typeof({{ending.Name}})));
                        await WaitForAsync(tenant, id, "completed_at IS NOT NULL", "the process has ended");
                    }

                {{SubscriberGenerator.Envelope(ending.Name).Replace(
                    "TenantId tenant)",
                    "TenantId tenant, Type message)",
                    StringComparison.Ordinal
                ).Replace($"typeof({ending.Name})", "message", StringComparison.Ordinal)}}

                    private Task WaitForAsync(TenantId tenant, Guid id, string state, string expectation) =>
                        FrappeApp.WaitUntilAsync(
                            async () =>
                                await app.ScalarAsRuntimeAsync<long>(
                                    tenant,
                                    $"SELECT count(*) FROM {{module.Schema}}.{{Words.Snake(
                    name
                )}}_sagas WHERE {{Words.Snake(aggregate.Id)}} = '{id}' AND {state}"
                                ) == 1,
                            expectation
                        );
                }
                """
            )
        );
    }
}
