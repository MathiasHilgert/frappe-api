namespace Frappe.Platform.Triggers;

/// <summary>The one declaration of the pipeline order, outermost step first.</summary>
public static class TriggerPipelineOrder
{
    public static IReadOnlyList<TriggerStep> Steps { get; } =
    [
        TriggerStep.Telemetry,
        TriggerStep.ExecutionStrategy,
        TriggerStep.UnitOfWorkOpen,
        TriggerStep.Authorization,
        TriggerStep.RequiredDependencies,
        TriggerStep.InboxDedupe,
        TriggerStep.DeadlineCheck,
        TriggerStep.IdempotencyReservation,
        TriggerStep.Handler,
        TriggerStep.PublishersAndOutbox,
        TriggerStep.Commit,
        TriggerStep.PostCommit,
    ];
}
