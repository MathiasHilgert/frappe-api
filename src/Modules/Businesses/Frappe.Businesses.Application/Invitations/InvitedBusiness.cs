using Frappe.Businesses.Application.Businesses;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Invitations;

/// <summary>What is told of a business to somebody who was invited to it.</summary>
/// <param name="Id">What names it in every route, once they are in.</param>
/// <param name="Name">What it is called.</param>
/// <param name="MainType">What it is above all.</param>
/// <param name="LogoUrl">Where its small logo is; none when it has no logo.</param>
internal sealed record InvitedBusiness(Guid Id, string Name, NamedType MainType, Uri? LogoUrl)
{
    /// <summary>In the language of whoever reads it.</summary>
    public static InvitedBusiness Of(
        Guid id,
        string name,
        string mainType,
        LocalizedText typeName,
        Uri? logoUrl,
        ICurrentLocale current
    ) => new(id, name, new(mainType, typeName.For(current.Reader, current.Locale)), logoUrl);
}
