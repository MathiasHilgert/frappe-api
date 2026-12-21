namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Requires, next to the message's policy, that the person proved who they are a moment ago: a session left open on a
/// desk is not enough. The platform checks it.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class StepUpAttribute : Attribute
{
    /// <summary>For how long a proof is good, whatever is done with it.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
}
