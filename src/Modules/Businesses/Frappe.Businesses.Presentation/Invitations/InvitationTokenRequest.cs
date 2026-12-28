using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Presentation.Invitations;

/// <summary>The link of an invitation.</summary>
/// <param name="Token">What the link carries after its <c>#token=</c>.</param>
internal sealed record InvitationTokenRequest(string Token)
{
    public Result<InvitationToken> ToToken()
    {
        var v = new RequestValidator();
        var token = v.Field("token", InvitationToken.Create(Token));
        return v.Build(() => token);
    }

    // It opens an account and a business: it never appears in a log or a debugger string.
    public override string ToString() => nameof(InvitationTokenRequest);
}
