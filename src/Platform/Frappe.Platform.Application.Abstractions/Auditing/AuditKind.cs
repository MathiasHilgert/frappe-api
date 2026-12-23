namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>What the audit takes an operation for, which decides how long it is kept and who may read it.</summary>
public enum AuditKind
{
    /// <summary>What it is by itself: a command is a change, and a query a delicate read.</summary>
    ByItself = 0,

    /// <summary>Somebody comes in, goes out or proves who they are. A failure is recorded too.</summary>
    Session = 1,
}
