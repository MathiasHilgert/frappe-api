using System.Linq.Expressions;
using Frappe.Platform.Application.Abstractions.Sagas;

namespace Frappe.Platform.Messaging.Sagas;

/// <summary>Saga state in the module's own schema, inside the step's unit of work. Provided by the persistence capability.</summary>
public interface ISagaStore
{
    ValueTask<TState?> FindAsync<TState>(
        string moduleName,
        Expression<Func<TState, bool>> match,
        CancellationToken cancellationToken
    )
        where TState : SagaState;

    void Add<TState>(string moduleName, TState state)
        where TState : SagaState;
}
