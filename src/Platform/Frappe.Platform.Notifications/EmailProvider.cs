namespace Frappe.Platform.Notifications;

/// <summary>Who delivers email.</summary>
public enum EmailProvider
{
    /// <summary>The local inbox of a development machine: it accepts everything and delivers nothing.</summary>
    Mailpit = 0,

    /// <summary>Resend, in production.</summary>
    Resend = 1,
}
