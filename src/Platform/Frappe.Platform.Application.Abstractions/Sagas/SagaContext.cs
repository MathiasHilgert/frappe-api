namespace Frappe.Platform.Application.Abstractions.Sagas;

/// <summary>What a saga step may do besides calling handlers. All of it happens only if the step commits.</summary>
public abstract class SagaContext
{
    /// <summary>Sends an asynchronous command to the module that declares it.</summary>
    /// <param name="command">The command.</param>
    /// <param name="expiresIn">Its deadline, shorter than the saga's own timeout for it.</param>
    /// <typeparam name="TCommand">The command type.</typeparam>
    public abstract void Send<TCommand>(TCommand command, TimeSpan? expiresIn = null)
        where TCommand : class;

    /// <summary>Has <paramref name="timeout"/> delivered to this saga after <paramref name="after"/>.</summary>
    public abstract void RequestTimeout<TTimeout>(TTimeout timeout, TimeSpan after)
        where TTimeout : class, IInternalMessage;

    /// <summary>Ends the saga. Whatever arrives for it later is dropped.</summary>
    public abstract void Complete();

    /// <summary>Records something, such as a metric, only if the step commits.</summary>
    public abstract void AfterCommit(Action action);
}
