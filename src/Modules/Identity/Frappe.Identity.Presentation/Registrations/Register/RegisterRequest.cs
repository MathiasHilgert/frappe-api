using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.Registrations.Register.Register;

namespace Frappe.Identity.Presentation.Registrations.Register;

/// <summary>What a person says to have an account.</summary>
/// <param name="GivenName">What they are called.</param>
/// <param name="Email">Where the code goes, and what they sign in with.</param>
/// <param name="Password">Any 10 characters or more. One that is in a known leak is refused.</param>
/// <param name="Accepted">The versions they were shown and accept: the ones in force.</param>
/// <param name="FamilyName">Their family name, when they give one.</param>
internal sealed record RegisterRequest(
    [property: MapsTo<PersonName>] string GivenName,
    [property: MapsTo<Email>] string Email,
    [property: MapsTo<NewPassword>] string Password,
    AcceptedVersions Accepted,
    [property: MapsTo<PersonName>] string? FamilyName = null
)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var givenName = v.Field("givenName", PersonName.Create(GivenName));
        var familyName = string.IsNullOrWhiteSpace(FamilyName)
            ? null
            : v.Field("familyName", PersonName.Create(FamilyName));
        var email = v.Field("email", Domain.Subjects.Email.Create(Email));
        var password = v.Field("password", NewPassword.Create(Password));
        var terms = v.Field("accepted.terms", DocumentVersion.Create(Accepted?.Terms));
        var privacy = v.Field("accepted.privacy", DocumentVersion.Create(Accepted?.Privacy));
        return v.Build(() => new Command(givenName, familyName, email, password, terms, privacy));
    }

    // The generated one would put the password in a log.
    public override string ToString() => nameof(RegisterRequest);
}
