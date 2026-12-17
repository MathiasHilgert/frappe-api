using System.Linq.Expressions;

namespace Frappe.Platform.Application.Abstractions.Sagas;

/// <summary>The key a message carries, waiting for the state property it matches.</summary>
/// <typeparam name="TState">The saga's state.</typeparam>
public sealed class SagaMessageKey<TState>
    where TState : SagaState
{
    private readonly SagaCorrelation<TState> _correlation;
    private readonly Type _message;
    private readonly Func<object, Guid> _key;

    internal SagaMessageKey(SagaCorrelation<TState> correlation, Type message, Func<object, Guid> key)
    {
        _correlation = correlation;
        _message = message;
        _key = key;
    }

    public void ToState(Expression<Func<TState, Guid>> property)
    {
        ArgumentNullException.ThrowIfNull(property);
        _correlation.Map(_message, _key, property);
    }
}
