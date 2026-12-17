namespace Frappe.Platform.Triggers;

/// <summary>The steps of the trigger pipeline. <see cref="TriggerPipelineOrder"/> declares their order.</summary>
public enum TriggerStep
{
    Telemetry = 0,
    ExecutionStrategy = 1,
    UnitOfWorkOpen = 2,
    Authorization = 3,
    RequiredDependencies = 4,
    InboxDedupe = 5,
    DeadlineCheck = 6,
    IdempotencyReservation = 7,
    Handler = 8,
    PublishersAndOutbox = 9,
    Commit = 10,
    PostCommit = 11,
}
