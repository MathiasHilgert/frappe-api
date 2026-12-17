namespace Frappe.Platform.Application.Abstractions.Sagas;

/// <summary>
/// One process that spans several messages. It only decides what happens next: business logic stays in the
/// command handlers it calls, which join the step's unit of work.
/// </summary>
/// <typeparam name="TState">What the saga remembers between messages.</typeparam>
public abstract class Saga<TState>
    where TState : SagaState, new()
{
    private TState? _state;

    protected TState State =>
        _state ?? throw new InvalidOperationException("A saga has state only while it handles a message.");

    internal void Attach(TState state) => _state = state;

    internal SagaCorrelation<TState> Correlation()
    {
        var correlation = new SagaCorrelation<TState>();
        Correlate(correlation);
        return correlation;
    }

    /// <summary>
    /// Says which saga each handled message belongs to. It is read once, before any saga exists, so it uses nothing
    /// but its argument.
    /// </summary>
    protected abstract void Correlate(SagaCorrelation<TState> by);
}
