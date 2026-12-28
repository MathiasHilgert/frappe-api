using System.Linq.Expressions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Messaging;
using Frappe.Platform.Messaging.Sagas;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Testing.Sagas;

/// <summary>Everything the saga runner reaches, in memory. A failed step leaves nothing behind but its answer.</summary>
/// <typeparam name="TState">The saga's state.</typeparam>
internal sealed class SagaWorld<TState> : ISagaStore, IMessageSender, IMessageScheduler, IAfterCommit, ITriggerContext
    where TState : SagaState
{
    private readonly List<Action> _afterCommit = [];
    private List<SentCommand> _sent = [];
    private List<RequestedTimeout> _timeouts = [];

    public List<TState> Sagas { get; } = [];

    public IReadOnlyList<SentCommand> Sent => _sent;

    public IReadOnlyList<RequestedTimeout> Timeouts => _timeouts;

    public string? ModuleName => "test";

    public TriggerKind? Trigger => TriggerKind.Saga;

    public Type? Message => null;

    public string? Reason => null;

    public TriggerSource? Source => null;

    public IReadOnlyList<AuditSubject> Subjects => [];

    public string? MessageId => null;

    public string? CorrelationId => null;

    public Guid? OperationId => null;

    public ActorReference? Initiator => null;

    public long? ExpectedVersion => null;

    public Locale? Locale => null;

    public ValueTask RunAsync(Func<CancellationToken, ValueTask> action, CancellationToken cancellationToken) =>
        action(cancellationToken);

    public void Begin()
    {
        _sent = [];
        _timeouts = [];
        _afterCommit.Clear();
    }

    public void End(bool committed)
    {
        if (committed)
        {
            foreach (var action in _afterCommit)
                action();
        }
        else
        {
            _sent = [];
            _timeouts = [];
        }
    }

    public ValueTask<T?> FindAsync<T>(
        string moduleName,
        Expression<Func<T, bool>> match,
        CancellationToken cancellationToken
    )
        where T : SagaState => ValueTask.FromResult(Sagas.Cast<T>().SingleOrDefault(match.Compile()));

    public void Add<T>(string moduleName, T state)
        where T : SagaState => Sagas.Add((TState)(object)state);

    public void Send<TMessage>(TMessage message, TimeSpan? expiresIn = null)
        where TMessage : class => _sent.Add(new SentCommand(message, expiresIn));

    public void SendTo<TMessage>(TenantId tenant, TMessage message)
        where TMessage : class => throw new NotSupportedException("A saga lives in one tenant and sends to no other.");

    public void Schedule(IInternalMessage message, DateTimeOffset deliverAt, string? subjectId = null) =>
        _timeouts.Add(new RequestedTimeout(message, deliverAt - TimeProvider.System.GetUtcNow()));

    public void Run(Action action) => _afterCommit.Add(action);
}
