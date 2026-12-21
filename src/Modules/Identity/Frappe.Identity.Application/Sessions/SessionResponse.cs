using Frappe.Identity.Domain.Sessions;

namespace Frappe.Identity.Application.Sessions;

/// <summary>A session that was just opened.</summary>
/// <param name="SessionId">What it is called in the list of sessions.</param>
/// <param name="Token">What every request sends as <c>Authorization: Bearer</c>. It is said once, and nobody can say it
/// again.</param>
/// <param name="IdleExpiresAt">When it ends if it is not used. Using it moves this.</param>
/// <param name="AbsoluteExpiresAt">When it ends however much it is used.</param>
internal sealed record SessionResponse(
    Guid SessionId,
    string Token,
    DateTimeOffset IdleExpiresAt,
    DateTimeOffset AbsoluteExpiresAt
)
{
    public static SessionResponse Of(Session session, SessionToken token)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(token);
        return new(session.Id.Value, token.Value, session.IdleExpiresAt, session.AbsoluteExpiresAt);
    }

    // The generated one would put the token in a log.
    public override string ToString() => nameof(SessionResponse);
}
