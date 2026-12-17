using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using Frappe.Platform.Application.Abstractions.Sagas;

namespace Frappe.Platform.Messaging.Sagas;

/// <summary>How the messages of one saga find its state, read once from <c>Correlate</c>.</summary>
/// <typeparam name="TState">The saga's state.</typeparam>
internal sealed class SagaModel<TState>
    where TState : SagaState, new()
{
    private readonly IReadOnlyDictionary<Type, Func<object, Guid>> _keys;
    private readonly PropertyInfo _stateKey;

    private SagaModel(SagaCorrelation<TState> correlation, PropertyInfo stateKey)
    {
        _keys = correlation.Keys;
        _stateKey = stateKey;
    }

    public static SagaModel<TState> Of(Type saga, IEnumerable<Type> handled)
    {
        // Correlate describes the saga type and uses none of its dependencies, so no constructor needs to run.
        var correlation = ((Saga<TState>)RuntimeHelpers.GetUninitializedObject(saga)).Correlation();
        var missing = handled.FirstOrDefault(message => !correlation.Keys.ContainsKey(message));
        if (missing is not null)
            throw new InvalidOperationException($"{saga.Name} handles {missing.Name} but does not correlate it.");

        return new(
            correlation,
            correlation.StateKey ?? throw new InvalidOperationException($"{saga.Name} correlates no message.")
        );
    }

    public Guid KeyOf(object message) => _keys[message.GetType()](message);

    public TState Start(Guid key, DateTimeOffset now)
    {
        var state = new TState
        {
            Id = Guid.CreateVersion7(now),
            Version = 1,
            StartedAt = now,
        };
        _stateKey.SetValue(state, key);
        return state;
    }

    /// <summary><c>state => state.Key == key</c>, with the key as a captured value so that it becomes a parameter.</summary>
    public Expression<Func<TState, bool>> Matches(Guid key)
    {
        var state = Expression.Parameter(typeof(TState), "state");
        Expression<Func<Guid>> captured = () => key;
        return Expression.Lambda<Func<TState, bool>>(
            Expression.Equal(Expression.Property(state, _stateKey), captured.Body),
            state
        );
    }
}
