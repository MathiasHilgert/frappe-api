using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.PasswordResets.RequestPasswordReset.RequestPasswordReset;

namespace Frappe.Identity.Presentation.PasswordResets.RequestPasswordReset;

/// <summary>The address whose password was forgotten.</summary>
internal sealed record RequestPasswordResetRequest([property: MapsTo<Email>] string Email)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var email = v.Field("email", Domain.Subjects.Email.Create(Email));
        return v.Build(() => new Command(email));
    }
}
