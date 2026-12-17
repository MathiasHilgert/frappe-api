using System.Linq.Expressions;
using System.Reflection;

namespace Frappe.Platform.Application.Abstractions.Sagas;

/// <summary>Maps each message a saga handles to the property of its state that identifies the saga.</summary>
/// <typeparam name="TState">The saga's state.</typeparam>
public sealed class SagaCorrelation<TState>
    where TState : SagaState
{
    private readonly Dictionary<Type, Func<object, Guid>> _keys = [];

    /// <summary>The one property every message correlates on.</summary>
    internal PropertyInfo? StateKey { get; private set; }

    internal IReadOnlyDictionary<Type, Func<object, Guid>> Keys => _keys;

    public SagaMessageKey<TState> Message<TMessage>(Func<TMessage, Guid> key)
        where TMessage : class
    {
        ArgumentNullException.ThrowIfNull(key);
        return new(this, typeof(TMessage), message => key((TMessage)message));
    }

    internal void Map(Type message, Func<object, Guid> key, Expression<Func<TState, Guid>> property)
    {
        if (property.Body is not MemberExpression { Member: PropertyInfo { CanWrite: true } state })
            throw new InvalidOperationException(
                $"{typeof(TState).Name} must correlate on one of its own settable properties."
            );

        if (StateKey is { } current && !string.Equals(current.Name, state.Name, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"{typeof(TState).Name} correlates on both {current.Name} and {state.Name}; every message of a saga uses the same key."
            );
        }

        StateKey = state;
        if (!_keys.TryAdd(message, key))
            throw new InvalidOperationException($"{message.Name} is correlated twice in {typeof(TState).Name}.");
    }
}
