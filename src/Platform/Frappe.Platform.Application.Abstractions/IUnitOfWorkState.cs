namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// Says whether the code that asks runs inside a unit of work. It is for what must refuse to run in one, such as a call
/// that takes seconds and that another module makes, where no analyzer sees it.
/// </summary>
public interface IUnitOfWorkState
{
    /// <summary>
    /// Whether the unit of work of the handler is open. It never is in a handler marked
    /// <see cref="ExternalEffectAttribute"/>, except inside of what it runs through <see cref="IUnitOfWorkScope"/>. The
    /// checks that run before a handler, in a short unit of work of their own, do not count.
    /// </summary>
    bool IsActive { get; }
}
