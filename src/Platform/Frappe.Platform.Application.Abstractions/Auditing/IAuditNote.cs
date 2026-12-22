namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// What a handler adds to the entry the audit writes by itself. Nobody has to: every change is recorded without it.
/// </summary>
public interface IAuditNote
{
    /// <summary>
    /// Why it is done, as somebody wrote it. It is kept encrypted, since it may name a person, and the last one given is
    /// the one that stays.
    /// </summary>
    void Because(string reason);
}
