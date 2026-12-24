namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Whether the caller of the current work holds a permission besides the one its message asks for. It is for showing less,
/// never for letting somebody do more: what a message needs is its policy.
/// </summary>
public interface ICallerPermissions
{
    /// <summary>Whether they hold it. When nobody can say, they do not.</summary>
    /// <param name="permission">A permission some module declares.</param>
    /// <param name="cancellationToken">Cancels the question.</param>
    ValueTask<bool> HoldAsync(string permission, CancellationToken cancellationToken);
}
