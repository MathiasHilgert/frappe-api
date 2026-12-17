using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Messaging.Sagas;

/// <summary>The trigger of a saga for one of its messages. The catalog closes it; a developer writes none.</summary>
/// <typeparam name="TSaga">The saga.</typeparam>
/// <typeparam name="TState">The saga's state.</typeparam>
/// <typeparam name="TMessage">A message it handles.</typeparam>
internal sealed class SagaSubscriber<TSaga, TState, TMessage>(IServiceProvider services) : ISubscriber<TMessage>
    where TSaga : Saga<TState>, IHandles<TMessage>
    where TState : SagaState, new()
    where TMessage : class
{
    public ValueTask<Result> Handle(IncomingMessage<TMessage> incoming, CancellationToken cancellationToken) =>
        ActivatorUtilities.CreateInstance<SagaStep<TSaga, TState>>(services).HandleAsync(incoming, cancellationToken);
}
