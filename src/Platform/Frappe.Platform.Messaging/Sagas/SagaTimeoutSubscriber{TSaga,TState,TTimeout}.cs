using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Messaging.Sagas;

/// <summary>The trigger of a saga for one of its timeouts.</summary>
/// <typeparam name="TSaga">The saga.</typeparam>
/// <typeparam name="TState">The saga's state.</typeparam>
/// <typeparam name="TTimeout">A timeout it handles.</typeparam>
internal sealed class SagaTimeoutSubscriber<TSaga, TState, TTimeout>(IServiceProvider services) : ISubscriber<TTimeout>
    where TSaga : Saga<TState>, IHandlesTimeout<TTimeout>
    where TState : SagaState, new()
    where TTimeout : class, IInternalMessage
{
    public ValueTask<Result> Handle(IncomingMessage<TTimeout> incoming, CancellationToken cancellationToken) =>
        ActivatorUtilities.CreateInstance<SagaStep<TSaga, TState>>(services).TimeoutAsync(incoming, cancellationToken);
}
