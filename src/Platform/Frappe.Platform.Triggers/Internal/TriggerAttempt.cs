using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>One attempt of a run, with a dependency injection scope of its own.</summary>
internal sealed class TriggerAttempt(TriggerRun run, int number, IServiceProvider services, ExecutionState state)
{
    public TriggerRun Run { get; } = run;

    public TriggerInvocation Invocation => Run.Invocation;

    public TriggerDescriptor Descriptor => Run.Descriptor;

    /// <summary>The number of the attempt, starting at 1.</summary>
    public int Number { get; } = number;

    public IServiceProvider Services { get; } = services;

    public ExecutionState State { get; } = state;

    public IInbox? Inbox { get; } = services.GetService<IInbox>();

    /// <summary>What the inbox knows the message by; <see langword="null"/> when no message caused the run.</summary>
    public InboxKey? InboxKey { get; } =
        run is { Descriptor.Consumer: { } consumer, Invocation.MessageId: { } messageId }
            ? new InboxKey(run.Descriptor.Module ?? string.Empty, consumer, messageId)
            : null;

    /// <summary>The steps that ran, in order.</summary>
    public List<TriggerStep> Steps { get; } =
    [TriggerStep.Telemetry, TriggerStep.ExecutionStrategy, TriggerStep.UnitOfWorkOpen];

    /// <summary>What the deadline check said.</summary>
    public bool IsExpired { get; set; }

    /// <summary>Whether it was refused because nobody could say whether it is allowed.</summary>
    public bool IsAuthorizerBroken { get; set; }
}
