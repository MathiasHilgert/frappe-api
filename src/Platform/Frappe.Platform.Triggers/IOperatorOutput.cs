namespace Frappe.Platform.Triggers;

/// <summary>
/// What a command tells whoever ran it, on the standard output of the process and never in the logs. It leaves once the work
/// is committed and the audit has it: what is refused shows nothing.
/// </summary>
public interface IOperatorOutput
{
    void WriteLine(string line);
}
