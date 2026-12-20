namespace Frappe.Platform.Application.Abstractions;

/// <summary>Who an alert reaches, and when.</summary>
public enum AlertSeverity
{
    /// <summary>Someone looks at it in working hours.</summary>
    Ticket,

    /// <summary>Someone is woken up.</summary>
    Page,
}
