namespace Frappe.Platform.Triggers;

/// <summary>The five places where work enters a module. Only they run the pipeline.</summary>
public enum TriggerKind
{
    Endpoint = 0,
    Subscriber = 1,
    Saga = 2,
    Job = 3,

    /// <summary>Somebody who runs the platform, by hand.</summary>
    Operator = 4,
}
