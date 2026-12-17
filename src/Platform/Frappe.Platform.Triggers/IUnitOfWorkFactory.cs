namespace Frappe.Platform.Triggers;

/// <summary>Opens the transaction of a unit of work on the scope's connection. Provided by the persistence capability.</summary>
public interface IUnitOfWorkFactory
{
    ValueTask<IUnitOfWorkSession> BeginAsync(
        IServiceProvider scope,
        UnitOfWorkOptions options,
        CancellationToken cancellationToken
    );
}
