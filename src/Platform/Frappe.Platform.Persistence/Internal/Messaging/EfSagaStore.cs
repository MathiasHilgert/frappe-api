using System.Linq.Expressions;
using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Messaging.Sagas;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>Saga state through the module's own DbContext: its tenant filter, its schema and its transaction.</summary>
internal sealed class EfSagaStore(IServiceProvider services, IEnumerable<ModuleDbContextRegistration> contexts)
    : ISagaStore
{
    public async ValueTask<TState?> FindAsync<TState>(
        string moduleName,
        Expression<Func<TState, bool>> match,
        CancellationToken cancellationToken
    )
        where TState : SagaState =>
        await ContextOf(moduleName).Set<TState>().SingleOrDefaultAsync(match, cancellationToken);

    public void Add<TState>(string moduleName, TState state)
        where TState : SagaState
    {
        ArgumentNullException.ThrowIfNull(state);
        ContextOf(moduleName).Add(state);
    }

    private ModuleDbContext ContextOf(string module)
    {
        var registration = contexts.Single(context => string.Equals(context.Module, module, StringComparison.Ordinal));
        return (ModuleDbContext)services.GetRequiredService(registration.Context);
    }
}
