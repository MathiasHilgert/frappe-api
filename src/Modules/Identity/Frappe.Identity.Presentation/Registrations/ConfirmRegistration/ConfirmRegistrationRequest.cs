using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.Registrations.ConfirmRegistration.ConfirmRegistration;

namespace Frappe.Identity.Presentation.Registrations.ConfirmRegistration;

/// <summary>The six digits of the mail.</summary>
internal sealed record ConfirmRegistrationRequest([property: MapsTo<OneTimeCode>] string Code)
{
    public Result<Command> ToCommand(RegistrationId registration, DeviceName? device)
    {
        var v = new RequestValidator();
        var code = v.Field("code", OneTimeCode.Create(Code));
        return v.Build(() => new Command(registration, code, device));
    }

    // The generated one would put the code in a log.
    public override string ToString() => nameof(ConfirmRegistrationRequest);
}
