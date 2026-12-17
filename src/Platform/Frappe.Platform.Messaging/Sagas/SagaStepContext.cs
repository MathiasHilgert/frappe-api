using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Sagas;

namespace Frappe.Platform.Messaging.Sagas;

internal sealed class SagaStepContext(
    SagaState state,
    IMessageSender sender,
    IMessageScheduler scheduler,
    IAfterCommit afterCommit,
    TimeProvider time
) : SagaContext
{
    public override void Send<TCommand>(TCommand command, TimeSpan? expiresIn = null) =>
        sender.Send(command, expiresIn);

    public override void RequestTimeout<TTimeout>(TTimeout timeout, TimeSpan after)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(after, TimeSpan.Zero);
        var due = time.GetUtcNow() + after;
        scheduler.Schedule(timeout, due, state.Id.ToString("D"));
        if (state.Deadline is not { } deadline || due > deadline)
            state.Deadline = due;
    }

    public override void Complete() => state.CompletedAt = time.GetUtcNow();

    public override void AfterCommit(Action action) => afterCommit.Run(action);
}
