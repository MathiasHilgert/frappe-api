using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Businesses.Application.Invitations.InviteOwner.InviteOwner;

namespace Frappe.Businesses.Presentation.Invitations.InviteOwner;

/// <summary>Who is invited to be an owner.</summary>
/// <param name="Email">The address the link is sent to. Only an account with it accepts.</param>
internal sealed record InviteOwnerRequest([property: MapsTo<InvitedEmail>] string Email)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var value = v.Field("email", InvitedEmail.Create(Email));
        return v.Build(() => new Command(value));
    }

    // It is personal, or it opens something: it never appears in a log or a debugger string.
    public override string ToString() => nameof(InviteOwnerRequest);
}
