using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging;
using Frappe.Platform.Messaging.Sagas;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Frappe.Platform.Testing.Sagas;

/// <summary>
/// The saga test kit: drives a saga one message at a time through the platform's own runner, with its state in
/// memory and the handlers it calls replaced. No database, no broker, no waiting.
/// </summary>
/// <typeparam name="TSaga">The saga.</typeparam>
/// <typeparam name="TState">Its state.</typeparam>
public sealed class SagaHarness<TSaga, TState>
    where TSaga : Saga<TState>
    where TState : SagaState, new()
{
    private readonly SagaWorld<TState> _world;
    private readonly ServiceProvider _services;

    /// <summary>Builds a harness with no saga started.</summary>
    /// <param name="configure">Registers what the saga's constructor takes.</param>
    public SagaHarness(Action<IServiceCollection> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var services = new ServiceCollection();
        configure(services);
        _services = services.BuildServiceProvider();
        _world = new SagaWorld<TState>();
    }

    /// <summary>The only saga this harness has started.</summary>
    public TState State => _world.Sagas.Single();

    /// <summary>How many sagas exist.</summary>
    public int Count => _world.Sagas.Count;

    /// <summary>What the last step sent.</summary>
    public IReadOnlyList<SentCommand> Sent => _world.Sent;

    /// <summary>What the last step asked to be reminded of.</summary>
    public IReadOnlyList<RequestedTimeout> Timeouts => _world.Timeouts;

    public Task<Result> HandleAsync<TMessage>(TMessage message)
        where TMessage : class => RunAsync(step => step.HandleAsync(Incoming(message), CancellationToken.None));

    /// <summary>Fires a timeout of the only saga, whatever its clock says.</summary>
    public Task<Result> TimeoutAsync<TTimeout>(TTimeout timeout)
        where TTimeout : class, IInternalMessage =>
        RunAsync(step => step.TimeoutAsync(Incoming(timeout), CancellationToken.None));

    private async Task<Result> RunAsync(Func<SagaStep<TSaga, TState>, ValueTask<Result>> run)
    {
        _world.Begin();
        var result = await run(
            new SagaStep<TSaga, TState>(
                _services,
                _world,
                _world,
                _world,
                _world,
                _world,
                TimeProvider.System,
                NullLogger<TSaga>.Instance
            )
        );
        _world.End(result.IsSuccess);
        return result;
    }

    private IncomingMessage<T> Incoming<T>(T message)
        where T : class
    {
        var now = TimeProvider.System.GetUtcNow();
        var envelope = new MessageEnvelope
        {
            Id = Guid.CreateVersion7().ToString("D"),
            Source = "frappe.test",
            Type = typeof(T).Name,
            Time = now,
            TenantId = new TenantId(Guid.CreateVersion7()),
            CorrelationId = Guid.NewGuid().ToString("N"),
            AggregateId = _world.Sagas.Count == 1 ? State.Id.ToString("D") : null,
        };
        return new IncomingMessage<T>(message, envelope, IsExpired: false);
    }
}
