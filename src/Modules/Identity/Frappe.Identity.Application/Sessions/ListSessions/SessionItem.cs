using Frappe.Identity.Domain.Sessions;

namespace Frappe.Identity.Application.Sessions.ListSessions;

/// <summary>One session of the caller.</summary>
/// <param name="Id">What closes it.</param>
/// <param name="Device">What it was opened on, as <c>Chrome, Windows</c>; none when the browser did not say.</param>
/// <param name="Method">How they proved who they are.</param>
/// <param name="OpenedAt">When it was opened.</param>
/// <param name="LastUsedAt">When it was last used, within five minutes.</param>
/// <param name="IsCurrent">Whether it is the one that asks.</param>
internal sealed record SessionItem(
    Guid Id,
    string? Device,
    SignInMethod Method,
    DateTimeOffset OpenedAt,
    DateTimeOffset LastUsedAt,
    bool IsCurrent
);
