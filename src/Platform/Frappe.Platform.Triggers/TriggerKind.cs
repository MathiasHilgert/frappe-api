namespace Frappe.Platform.Triggers;

/// <summary>The four places where work enters a module. Only they run the pipeline.</summary>
public enum TriggerKind
{
    Endpoint = 0,
    Subscriber = 1,
    Saga = 2,
    Job = 3,
}
