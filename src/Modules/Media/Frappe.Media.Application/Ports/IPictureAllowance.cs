namespace Frappe.Media.Application.Ports;

/// <summary>
/// How many pictures the current business asks for in a day, used or not: each one is room in the store, and work that whoever
/// prepares them charges for.
/// </summary>
internal interface IPictureAllowance
{
    /// <summary>Takes one, or says how long until there is one.</summary>
    Task<TimeSpan?> TakeAsync(CancellationToken cancellationToken);
}
