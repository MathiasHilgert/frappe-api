namespace Frappe.Platform.Triggers;

/// <summary>What an <see cref="IOperatorCommand"/> is called on the command line.</summary>
/// <param name="name">Words in lower case, with hyphens: <c>give-account-back</c>.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class OperatorCommandAttribute(string name) : Attribute
{
    public string Name { get; } = name;

    /// <summary>
    /// Whether it works in one tenant, which whoever runs it names with <c>--tenant</c>. What it does there is in the audit
    /// of that tenant, as done by whoever runs the platform. Any other runs in none.
    /// </summary>
    public bool InTenant { get; init; }
}
