using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>The real trigger pipeline over the Widgets handlers, with every seam replaced by a fake.</summary>
internal sealed class PipelineHarness : IAsyncDisposable
{
    public const string Consumer = "widgets.test_consumer";

    private readonly ServiceProvider _provider;

    public PipelineHarness(bool defaultAuthorizer = false)
    {
        UnitOfWork = new UnitOfWorkLog();
        Audit = new FakeAuditRecorder(UnitOfWork);
        Inbox = new FakeInbox(UnitOfWork);
        Idempotency = new FakeIdempotencyStore(UnitOfWork);
        Authorizer.Granted.UnionWith([
            "widgets.widget.assemble",
            "widgets.widget.archive",
            "widgets.widget.replace",
            "widgets.widget.view",
        ]);

        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(Time);
        services.AddSingleton<IUnitOfWorkFactory>(UnitOfWork);
        services.AddSingleton<IAuditRecorder>(Audit);
        services.AddSingleton<ITriggerRetryStrategy, RetryTransientFailures>();
        services.AddSingleton<IInbox>(Inbox);
        services.AddSingleton<IIdempotencyStore>(Idempotency);
        services.AddSingleton<IDependencyHealth>(Health);
        if (!defaultAuthorizer)
            services.AddSingleton<IAuthorizer>(Authorizer);

        services.AddFrappeTriggers();
        services.AddSingleton<ILoggerProvider>(Logs);

        services.AddSingleton(Store);
        services.AddScoped<FakeWidgetRepository>();
        services.AddScoped<IWidgetRepository>(provider => provider.GetRequiredService<FakeWidgetRepository>());
        services.AddScoped<IGetWidgetQueryService>(_ => new FakeGetWidgetQueryService());
        services.AddScoped<ICommandHandler<AssembleWidget, Result<WidgetId>>, AssembleWidgetHandler>();
        services.AddScoped<ICommandHandler<ArchiveWidget, Result>, ArchiveWidgetHandler>();
        services.AddScoped<
            ICommandHandler<Application.Widgets.ReplaceWidget.ReplaceWidget, Result<WidgetId>>,
            Application.Widgets.ReplaceWidget.ReplaceWidgetHandler
        >();
        services.AddScoped<IQueryHandler<GetWidget, Result<WidgetResponse>>, GetWidgetHandler>();
        _provider = services.BuildServiceProvider(validateScopes: true);
    }

    public FakeIdempotencyStore Idempotency { get; }

    public CapturedLogs Logs { get; } = new();

    public WidgetStore Store { get; } = new();

    public UnitOfWorkLog UnitOfWork { get; }

    public FakeAuditRecorder Audit { get; }

    public FakeInbox Inbox { get; }

    public FakeAuthorizer Authorizer { get; } = new();

    public FakeDependencyHealth Health { get; } = new();

    public FakeTimeProvider Time { get; } = new(WidgetBuilder.Now);

    public ITriggerPipeline Pipeline => _provider.GetRequiredService<ITriggerPipeline>();

    public static AssembleWidget Command(string name = "Sprocket") =>
        new(WidgetBuilder.Name(name), [WidgetBuilder.Part()]);

    public static IdempotencyRequest Key(string key) =>
        new(new TenantId(Guid.Empty), "user-1", key, "hash", Guid.NewGuid());

    public static TriggerInvocation Invocation<TMessage, THandler>(
        ICurrentPrincipal? principal = null,
        TriggerKind kind = TriggerKind.Endpoint
    ) =>
        new()
        {
            Descriptor = TriggerDescriptor.For(kind, typeof(THandler).Name, typeof(TMessage), typeof(THandler)),
            Principal = principal ?? TestPrincipal.User,
        };

    /// <summary>Runs a command the way a trigger does: the handler is resolved from the attempt's scope.</summary>
    public ValueTask<TriggerOutcome<T>> DispatchAsync<TCommand, T>(TCommand command, TriggerInvocation invocation)
        where TCommand : ICommand<T>
        where T : IOutcome =>
        Pipeline.RunAsync(
            invocation,
            (scope, token) => scope.Services.GetRequiredService<ICommandHandler<TCommand, T>>().Handle(command, token),
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

    public ValueTask<TriggerOutcome<Result<WidgetId>>> AssembleAsync(
        string name = "Sprocket",
        TriggerInvocation? invocation = null
    ) =>
        DispatchAsync<AssembleWidget, Result<WidgetId>>(
            Command(name),
            invocation ?? Invocation<AssembleWidget, AssembleWidgetHandler>()
        );

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
