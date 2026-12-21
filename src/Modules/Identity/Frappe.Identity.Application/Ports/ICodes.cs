using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Registrations;

namespace Frappe.Identity.Application.Ports;

/// <summary>
/// Works out a code from the request it belongs to and a secret key. Nothing keeps it: neither the database nor the
/// message that asks for its mail.
/// </summary>
internal interface ICodes
{
    /// <summary>The same registration and number always give the same code.</summary>
    /// <param name="registration">What the code is for.</param>
    /// <param name="number">Which code of that registration.</param>
    OneTimeCode Of(RegistrationId registration, int number);

    /// <summary>The same reset and number always give the same code.</summary>
    /// <param name="reset">What the code is for.</param>
    /// <param name="number">Which code of that reset.</param>
    OneTimeCode Of(PasswordResetId reset, int number);

    /// <summary>The same change and number always give the same code.</summary>
    /// <param name="change">What the code is for.</param>
    /// <param name="number">Which code of that change.</param>
    OneTimeCode Of(EmailChangeId change, int number);
}
