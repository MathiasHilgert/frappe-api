using System.Linq.Expressions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Messaging.Sagas;

/// <summary>
/// The saga runner's work for one delivery: find the saga, run one step of it and leave its new state to the unit
/// of work the trigger pipeline opened. The version moves with every step, even one that changes nothing: two steps
/// that both decided on the same state must not both commit.
/// </summary>
/// <typeparam name="TSaga">The saga.</typeparam>
/// <typeparam name="TState">Its state.</typeparam>
internal sealed partial class SagaStep<TSaga, TState>(
    IServiceProvider services,
    ISagaStore store,
    IMessageSender sender,
    IMessageScheduler scheduler,
    IAfterCommit afterCommit,
    ITriggerContext trigger,
    TimeProvider time,
    ILogger<TSaga> logger
)
    where TSaga : Saga<TState>
    where TState : SagaState, new()
{
    private static readonly SagaModel<TState> Model = SagaModel<TState>.Of(typeof(TSaga), handled: []);

    private string Module => trigger.ModuleName!;

    public async ValueTask<Result> HandleAsync<TMessage>(
        IncomingMessage<TMessage> incoming,
        CancellationToken cancellationToken
    )
        where TMessage : class
    {
        var key = Model.KeyOf(incoming.Payload);
        var state = await store.FindAsync(Module, Model.Matches(key), cancellationToken);
        var starts = typeof(IStartedBy<TMessage>).IsAssignableFrom(typeof(TSaga));
        if (starts && state is null)
        {
            state = Model.Start(key, time.GetUtcNow());
            store.Add(Module, state);
        }
        else if (starts || state is null or { IsCompleted: true })
        {
            return Ignore(incoming.Id, state, starts);
        }
        else
        {
            state.Version++;
        }

        var saga = Create(state);
        return await ((IHandles<TMessage>)saga).Handle(incoming.Payload, Context(state), cancellationToken);
    }

    public async ValueTask<Result> TimeoutAsync<TTimeout>(
        IncomingMessage<TTimeout> incoming,
        CancellationToken cancellationToken
    )
        where TTimeout : class, IInternalMessage
    {
        if (!Guid.TryParse(incoming.Envelope.AggregateId, out var id))
            throw new InvalidOperationException($"The timeout {incoming.Id} names no saga.");

        Expression<Func<TState, bool>> match = state => state.Id == id;
        var state = await store.FindAsync(Module, match, cancellationToken);
        if (state is null or { IsCompleted: true })
            return Ignore(incoming.Id, state, starts: false);

        state.Version++;
        var waited = state.Deadline;
        var saga = Create(state);
        var result = await ((IHandlesTimeout<TTimeout>)saga).Timeout(
            incoming.Payload,
            Context(state),
            cancellationToken
        );

        // The last timeout fired, and the step neither completed the saga nor asked for another.
        if (
            result.IsSuccess
            && !state.IsCompleted
            && state.Deadline == waited
            && (incoming.Envelope.DeliverAt is not { } due || due >= waited)
        )
            afterCommit.Run(() => Expire(state.Id));

        return result;
    }

    private TSaga Create(TState state)
    {
        var saga = ActivatorUtilities.CreateInstance<TSaga>(services);
        saga.Attach(state);
        return saga;
    }

    private SagaStepContext Context(TState state) => new(state, sender, scheduler, afterCommit, time);

    private Result Ignore(string messageId, TState? state, bool starts)
    {
        var reason = (state, starts) switch
        {
            (null, _) => "unknown",
            (_, true) => "already_started",
            _ => "completed",
        };
        afterCommit.Run(() =>
        {
            SagaTelemetry.RecordIgnored(typeof(TSaga).Name, reason);
            Log.Ignored(logger, typeof(TSaga).Name, messageId, reason);
        });
        return Result.Success;
    }

    private void Expire(Guid sagaId)
    {
        SagaTelemetry.RecordExpired(typeof(TSaga).Name);
        Log.Expired(logger, typeof(TSaga).Name, sagaId);
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Information, Message = "{Saga} dropped message {MessageId}: {Reason}.")]
        public static partial void Ignored(ILogger logger, string saga, string messageId, string reason);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "{Saga} {SagaId} is still open after its last timeout; it needs a person."
        )]
        public static partial void Expired(ILogger logger, string saga, Guid sagaId);
    }
}
