namespace Frappe.Cli.Scaffolding;

/// <summary>
/// Creates a job that works through the aggregates nobody has touched for a while, tenant by tenant: the schedule, the
/// command it runs and its handler, in batches of one transaction.
/// </summary>
internal static class JobGenerator
{
    private const string Listing = "ListUntouchedSinceAsync";

    public static void Generate(Workspace files, Aggregate aggregate, string name, string schedule, string? domainEvent)
    {
        aggregate.Required();
        if (!Words.IsPascal(name) || !name.EndsWith(aggregate.Plural, StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"A job says what it does to many: Expire{aggregate.Plural}, not '{name}'."
            );

        // ArchiveStaleOrders archives an order; which ones is for the query to say.
        var verb = Words.Split(name)[0];
        var change = UseCase.Of(aggregate, verb + aggregate.Name, domainEvent);
        if (!CodeFile.HasMember(files.Read(aggregate.File), aggregate.Name, verb))
            CommandGenerator.AddToAggregate(files, change);
        if (!CodeFile.HasMember(files.Read(PortFile(aggregate)), aggregate.Repository, Listing))
            AddListing(files, aggregate);

        AuditTextFiles.AddAction(files, aggregate.Module, name);
        Application(files, aggregate, name, verb);
        Job(files, aggregate, name, schedule);
        UnitTests(files, aggregate, name, change);
        IntegrationTests(files, aggregate, name, change);
    }

    private static string PortFile(Aggregate aggregate) =>
        Path.Combine(aggregate.Module.Application, "Ports", aggregate.Repository + ".cs");

    private static void AddListing(Workspace files, Aggregate aggregate)
    {
        var (module, name) = (aggregate.Module, aggregate.Name);
        var signature =
            $"Task<IReadOnlyList<{name}>> {Listing}(DateTimeOffset before, int limit, CancellationToken cancellationToken)";
        files.Change(PortFile(aggregate), code => CodeFile.AddMethod(code, aggregate.Repository, signature + ";"));
        files.Change(
            Path.Combine(module.Infrastructure, "Persistence", aggregate.Plural, name + "Repository.cs"),
            code =>
                CodeFile.AddUsing(
                    CodeFile.AddMethod(
                        code,
                        name + "Repository",
                        $$"""
                        public async {{signature}} =>
                            await context
                                .{{aggregate.Plural}}.Where({{aggregate.One}} => EF.Property<DateTimeOffset>({{aggregate.One}}, AuditColumns.ModifiedAt) < before)
                                .OrderBy({{aggregate.One}} => EF.Property<DateTimeOffset>({{aggregate.One}}, AuditColumns.ModifiedAt))
                                .Take(limit)
                                .ToListAsync(cancellationToken);
                        """
                    ),
                    Namespaces.Persistence
                )
        );
        files.Change(Path.Combine(module.UnitTests, "Fakes", $"Fake{name}Repository.cs"), code =>
            CodeFile.AddMethod(
                code,
                $"Fake{name}Repository",
                $"""
                /// <summary>Only the database knows when one last changed: here, everything stored did long ago.</summary>
                    public {signature} => Task.FromResult<IReadOnlyList<{name}>>([.. stored.Take(limit)]);
                """
            )
        );
    }

    private static void Application(Workspace files, Aggregate aggregate, string name, string verb)
    {
        var folder = Path.Combine(aggregate.Module.Application, aggregate.Plural, name);
        var space = $"{aggregate.Namespace("Application")}.{name}";
        files.Create(
            Path.Combine(folder, name + ".cs"),
            CodeFile.Write(
                space,
                [Namespaces.Abstractions, Namespaces.Authorization, Namespaces.Primitives],
                $"""
                /// <summary>Works through the {Words.Sentence(
                    aggregate.Plural
                )} nobody has touched for a while.</summary>
                /// <param name="AsOf">The tick that asked, never the current time: repeating it gives the same result.</param>
                [System]
                internal sealed record {name}(DateTimeOffset AsOf) : ICommand<Result>;
                """
            )
        );
        files.Create(
            Path.Combine(folder, name + "Handler.cs"),
            CodeFile.Write(
                space,
                [Namespaces.Abstractions, Namespaces.Primitives, $"Frappe.{aggregate.Module.Name}.Application.Ports"],
                $$"""
                internal sealed class {{name}}Handler({{aggregate.Repository}} {{aggregate.Many}}, TimeProvider time) : ICommandHandler<{{name}}, Result>
                {
                    // One transaction, so a bounded batch: what is left waits for the next tick.
                    private const int BatchSize = 100;

                    private static readonly TimeSpan UntouchedFor = TimeSpan.FromDays(365);

                    public async ValueTask<Result> Handle({{name}} command, CancellationToken cancellationToken)
                    {
                        var due = await {{aggregate.Many}}.{{Listing}}(command.AsOf - UntouchedFor, BatchSize, cancellationToken);
                        foreach (var {{aggregate.One}} in due)
                        {
                            var changed = {{aggregate.One}}.{{verb}}(time.GetUtcNow());
                            if (changed.IsFailure)
                                return changed;
                        }

                        return Result.Success;
                    }
                }
                """
            )
        );
    }

    private static void Job(Workspace files, Aggregate aggregate, string name, string schedule) =>
        files.Create(
            Path.Combine(aggregate.Module.Presentation, aggregate.Plural, name, name + "Job.cs"),
            CodeFile.Write(
                $"{aggregate.Namespace("Presentation")}.{name}",
                [
                    Namespaces.Abstractions,
                    Namespaces.Primitives,
                    Namespaces.Scheduling,
                    $"Command = {aggregate.Namespace("Application")}.{name}.{name}",
                ],
                $$"""
                [Schedule("{{schedule}}"), PerTenant]
                internal sealed class {{name}}Job(ICommandHandler<Command, Result> handler) : IJob
                {
                    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
                        handler.Handle(new(context.ScheduledAt), cancellationToken);
                }
                """
            )
        );

    private static void UnitTests(Workspace files, Aggregate aggregate, string name, UseCase change)
    {
        var tests = $"Frappe.{aggregate.Module.Name}.UnitTests";
        files.Create(
            Path.Combine(aggregate.Module.UnitTests, aggregate.Plural, name + "HandlerTests.cs"),
            CodeFile.Write(
                $"{tests}.{aggregate.Plural}",
                [
                    $"{aggregate.Namespace("Application")}.{name}",
                    $"{aggregate.Namespace("Domain")}.Events",
                    $"{tests}.Builders",
                    $"{tests}.Fakes",
                    Namespaces.Domain,
                    Namespaces.FakeTime,
                ],
                $$"""
                public sealed class {{name}}HandlerTests
                {
                    [Test]
                    public async Task {{name}}_ChangesEveryOneThatIsDue()
                    {
                        var first = new {{aggregate.Name}}Builder().Named("First").Build();
                        var second = new {{aggregate.Name}}Builder().Named("Second").Build();
                        var handler = new {{name}}Handler(
                            new Fake{{aggregate.Name}}Repository(first, second),
                            new FakeTimeProvider({{aggregate.Name}}Builder.Now)
                        );

                        var result = await handler.Handle(new({{aggregate.Name}}Builder.Now), CancellationToken.None);

                        await Assert.That(result.IsSuccess).IsTrue();
                        foreach (var one in new[] { first, second })
                            await Assert.That(((IAggregateRoot)one).DomainEvents.Single()).IsTypeOf<{{change.Event}}>();
                    }
                }
                """
            )
        );
    }

    private static void Fixture(Workspace files, ModuleFolder module, string tests)
    {
        var fixture = Path.Combine(module.IntegrationTests, "JobsApp.cs");
        if (files.Exists(fixture))
            return;

        files.Create(
            fixture,
            CodeFile.Write(
                tests,
                [Namespaces.Scheduling, Namespaces.Services],
                $$"""
                /// <summary>
                /// A database and a tenant directory of its own for the tests that run jobs: a tick reaches every active tenant there
                /// is, and tests that share a fixture are each other's tenants.
                /// </summary>
                public sealed class JobsApp : {{module.Name}}App
                {
                    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

                    protected override void Configure(IServiceCollection services)
                    {
                        base.Configure(services);
                        services.AddFrappeJobLauncher();
                    }
                }
                """
            )
        );
    }

    private static void IntegrationTests(Workspace files, Aggregate aggregate, string name, UseCase change)
    {
        var module = aggregate.Module;
        var tests = $"Frappe.{module.Name}.IntegrationTests";
        Fixture(files, module, tests);
        files.Create(
            Path.Combine(module.IntegrationTests, aggregate.Plural, name + "JobTests.cs"),
            CodeFile.Write(
                $"{tests}.{aggregate.Plural}",
                [Namespaces.Scheduling, Namespaces.Testing],
                $$"""
                [ClassDataSource<JobsApp>(Shared = SharedType.PerTestSession)]
                [NotInParallel(nameof(JobsApp))]
                public sealed class {{name}}JobTests(JobsApp app)
                {
                    [Test]
                    public async Task Tick_ChangesWhatNobodyTouched_InEveryTenant()
                    {
                        var tenants = new[] { await app.NewTenantAsync(), await app.NewTenantAsync() };
                        foreach (var tenant in tenants)
                            await app.New{{aggregate.Name}}Async(tenant);

                        var outcome = await app.Launcher.RunAsync(
                            "{{module.Schema}}.{{Words.Snake(name)}}",
                            TimeProvider.System.GetUtcNow().AddDays(366),
                            CancellationToken.None
                        );

                        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
                        foreach (var tenant in tenants)
                            await FrappeApp.WaitUntilAsync(
                                async () =>
                                    await app.ScalarAsRuntimeAsync<long>(
                                        tenant,
                                        "SELECT count(*) FROM {{module.Schema}}.{{aggregate.Table}} WHERE {{Words.Snake(
                    change.Moment
                )}} IS NOT NULL"
                                    ) == 1,
                                "the tenant's run has changed it"
                            );
                    }
                }
                """
            )
        );
    }
}
