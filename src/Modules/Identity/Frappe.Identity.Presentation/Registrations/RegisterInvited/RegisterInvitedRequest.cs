using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Presentation.Registrations.Register;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.Registrations.RegisterInvited.RegisterInvited;

namespace Frappe.Identity.Presentation.Registrations.RegisterInvited;

/// <summary>What somebody who was invited says to have an account. Their address is the one the link was sent to.</summary>
/// <param name="Token">The one of the link, as it came.</param>
/// <param name="GivenName">What they are called.</param>
/// <param name="Password">Any 10 characters or more. One that is in a known leak is refused.</param>
/// <param name="Accepted">The versions they were shown and accept: the ones in force.</param>
/// <param name="FamilyName">Their family name, when they give one.</param>
internal sealed record RegisterInvitedRequest(
    [property: MapsTo<AddressToken>] string Token,
    [property: MapsTo<PersonName>] string GivenName,
    [property: MapsTo<NewPassword>] string Password,
    AcceptedVersions Accepted,
    [property: MapsTo<PersonName>] string? FamilyName = null
)
{
    public Result<Command> ToCommand(DeviceName? device)
    {
        var v = new RequestValidator();
        var token = v.Field("token", AddressToken.Create(Token));
        var givenName = v.Field("givenName", PersonName.Create(GivenName));
        var familyName = string.IsNullOrWhiteSpace(FamilyName)
            ? null
            : v.Field("familyName", PersonName.Create(FamilyName));
        var password = v.Field("password", NewPassword.Create(Password));
        var terms = v.Field("accepted.terms", DocumentVersion.Create(Accepted?.Terms));
        var privacy = v.Field("accepted.privacy", DocumentVersion.Create(Accepted?.Privacy));
        return v.Build(() => new Command(token, givenName, familyName, password, terms, privacy, device));
    }

    // The generated one would put the token and the password in a log.
    public override string ToString() => nameof(RegisterInvitedRequest);
}
