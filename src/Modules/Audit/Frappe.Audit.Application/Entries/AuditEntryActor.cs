namespace Frappe.Audit.Application.Entries;

/// <summary>Somebody, or something, that acts.</summary>
/// <param name="Type">What kind: a person, the system, whoever runs the platform.</param>
/// <param name="Id">Which one, when the kind has ids.</param>
/// <param name="Name">What they were called that day; none when it is not known, or was erased.</param>
internal sealed record AuditEntryActor(string Type, string? Id, string? Name)
{
    // A personal value never appears in a log or a debugger string.
    public override string ToString() => $"{Type}:{Id}";
}
