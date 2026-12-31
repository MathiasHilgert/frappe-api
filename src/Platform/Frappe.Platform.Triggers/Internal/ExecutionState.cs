using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>
/// The per-scope state of a trigger attempt: its principal, its ambient unit of work and its post-commit actions.
/// </summary>
internal sealed partial class ExecutionState(ILogger<ExecutionState> logger)
    : ICurrentPrincipal,
        ICurrentLocale,
        ITriggerContext,
        IAuditNote,
        IOncePerRun,
        ICurrentRequestKey,
        IUnitOfWorkState
{
    private readonly List<Func<CancellationToken, ValueTask>> _afterCommit = [];
    private readonly List<AuditSubject> _subjects = [];
    private ICurrentPrincipal? _principal;
    private Locale? _reader;
    private LocaleDefaults _defaults;
    private Actor? _proved;
    private RequestKey? _requestKey;
    private IDictionary<string, object?> _done = new Dictionary<string, object?>(StringComparer.Ordinal);

    /// <summary>
    /// The caller as the pipeline was given it, which is how an authorizer is always asked: one may look for more in it than
    /// the port says.
    /// </summary>
    public ICurrentPrincipal? Principal => _principal;

    public PrincipalKind Kind => _principal?.Kind ?? PrincipalKind.Anonymous;

    public Actor Actor => _proved ?? _principal?.Actor ?? Actor.Anonymous;

    public string? SubjectId => _principal?.SubjectId;

    public string? SessionId => _principal?.SessionId;

    public DateTimeOffset? ProvenAt => _principal?.ProvenAt;

    public TenantId? TenantId => _principal?.TenantId;

    public IUnitOfWorkSession? Session { get; private set; }

    bool IUnitOfWorkState.IsActive => Session is not null;

    public InboxKey? InboxKey { get; set; }

    public string? ModuleName { get; private set; }

    public TriggerKind? Trigger { get; private set; }

    public Type? Message { get; private set; }

    public string? Reason { get; private set; }

    public TriggerSource? Source { get; private set; }

    public IReadOnlyList<AuditSubject> Subjects => _subjects;

    /// <summary>Whether a failure is one of somebody who tried to come in.</summary>
    public bool IsTryToComeIn { get; private set; }

    /// <summary>Whether what is read goes on from a read the audit already has.</summary>
    public bool IsReadFollowed { get; private set; }

    public string? MessageId { get; private set; }

    public string? CorrelationId { get; private set; }

    public Guid? OperationId { get; private set; }

    public ActorReference? Initiator { get; private set; }

    /// <summary>Whether a part that the caller sent no version of is being written.</summary>
    public bool IsWritingFirst { get; set; }

    public long? ExpectedVersion
    {
        get => IsWritingFirst ? null : field;
        private set;
    }

    public Locale? Locale { get; private set; }

    Locale ICurrentLocale.Locale =>
        Locale ?? throw new InvalidOperationException("No trigger is running, so there is no current locale.");

    RequestKey ICurrentRequestKey.Key =>
        _requestKey
        ?? throw new InvalidOperationException(
            "This run has no key of its request: its endpoint requires no Idempotency-Key, or the platform keeps it."
        );

    Locale ICurrentLocale.Reader => _reader ?? ((ICurrentLocale)this).Locale;

    /// <summary>Starts an attempt.</summary>
    /// <param name="invocation">The run.</param>
    /// <param name="operationId">The run, shared by its attempts.</param>
    /// <param name="done">What the run did once, shared by its attempts.</param>
    public void Enter(TriggerInvocation invocation, Guid operationId, IDictionary<string, object?> done)
    {
        _done = done;
        _principal = invocation.Principal;
        ModuleName = invocation.Descriptor.Module;
        Trigger = invocation.Descriptor.Kind;
        Message = invocation.Descriptor.Message;
        Reason = invocation.Reason;
        Source = invocation.Source;
        MessageId = invocation.MessageId;
        CorrelationId = invocation.CorrelationId;
        OperationId = operationId;
        Initiator = invocation.Initiator ?? invocation.Principal.Actor.AsInitiator();
        ExpectedVersion = invocation.ExpectedVersion;
        _requestKey = invocation.RequestKey;
    }

    public void Because(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Reason = reason;
    }

    public void About<TAggregate>(string id)
        where TAggregate : IAggregateRoot => About(typeof(TAggregate).Name, id);

    public void About(string kind, string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        AuditSubject subject = new(kind, id);
        if (!_subjects.Contains(subject))
            _subjects.Add(subject);
    }

    public void TriesToComeIn() => IsTryToComeIn = true;

    public void FollowsARead() => IsReadFollowed = true;

    public void ProvedToBe(Actor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (Kind != PrincipalKind.Anonymous)
            return;

        _proved = actor;
        Initiator ??= actor.AsInitiator();
    }

    /// <summary>What the audit writes of this run when no unit of work leaves it.</summary>
    public AuditNotice Notice(AuditNoticeKind kind, TriggerDescriptor descriptor) =>
        new()
        {
            Kind = kind,
            Descriptor = descriptor,
            OperationId = OperationId!.Value,
            TenantId = TenantId,
            Actor = Actor,
            SessionId = SessionId,
            CorrelationId = CorrelationId,
            Initiator = Initiator,
            Reason = Reason,
            Source = Source,
            Subjects = [.. _subjects],
        };

    async ValueTask<T> IOncePerRun.RunAsync<T>(
        string name,
        Func<CancellationToken, ValueTask<T>> work,
        CancellationToken cancellationToken
    )
    {
        if (_done.TryGetValue(name, out var before))
            return (T)before!;

        var given = await work(cancellationToken);
        _done[name] = given;
        return given;
    }

    /// <summary>Settles the languages of the run, once the unit of work that may have to ask for it is open.</summary>
    /// <param name="locales">The languages.</param>
    /// <param name="defaults">Which of them the caller did not ask for.</param>
    public void Speak(SettledLocales locales, LocaleDefaults defaults)
    {
        ArgumentNullException.ThrowIfNull(locales);
        (Locale, _reader, _defaults) = (locales.System, locales.Reader, defaults);
    }

    /// <summary>Changes the languages that the caller did not ask for, in the run a tenant is born in.</summary>
    public void SpeakUnlessAsked(SettledLocales locales)
    {
        ArgumentNullException.ThrowIfNull(locales);
        if (_defaults.HasFlag(LocaleDefaults.System))
            Locale = locales.System;

        if (_defaults.HasFlag(LocaleDefaults.Reader))
            _reader = locales.Reader;
    }

    public void Attach(IUnitOfWorkSession session) => Session = session;

    public void Detach()
    {
        Session = null;
        _afterCommit.Clear();
    }

    public void AfterCommit(Action action)
    {
        if (Session is null)
            action();
        else
            _afterCommit.Add(_ =>
            {
                action();
                return ValueTask.CompletedTask;
            });
    }

    public ValueTask AfterCommitAsync(Func<CancellationToken, ValueTask> action, CancellationToken cancellationToken)
    {
        if (Session is null)
            return action(cancellationToken);

        _afterCommit.Add(action);
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Runs what waited for the commit. The work is already done and nothing here can undo it, so a failure is
    /// logged, and a caller that went away does not stop it.
    /// </summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The unit of work has committed: answering with a failure would be a lie. The exception is logged."
    )]
    public async ValueTask RunAfterCommitAsync()
    {
        Func<CancellationToken, ValueTask>[] actions = [.. _afterCommit];
        _afterCommit.Clear();
        foreach (var action in actions)
        {
            try
            {
                await action(CancellationToken.None);
            }
            catch (Exception exception)
            {
                Log.AfterCommitFailed(logger, exception, ModuleName);
            }
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "A post-commit action of the module {Module} failed; the change itself is committed."
        )]
        public static partial void AfterCommitFailed(ILogger logger, Exception exception, string? module);
    }
}
