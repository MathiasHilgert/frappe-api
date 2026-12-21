using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Presentation.Technicians;

internal sealed record TechnicianEmailRequest([property: MapsTo<ContactEmail>] string Email)
{
    public Result<ContactEmail> ToEmail()
    {
        var v = new RequestValidator();
        var email = v.Field("email", ContactEmail.Create(Email));
        return v.Build(() => email);
    }
}
