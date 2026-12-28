using Frappe.Businesses.Application.Businesses;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Invitations;

/// <summary>What is told of a business to somebody who was invited to it.</summary>
/// <param name="Id">What names it in every route, once they are in.</param>
/// <param name="Name">What it is called.</param>
/// <param name="MainType">What it is above all.</param>
internal sealed record InvitedBusiness(Guid Id, string Name, NamedType MainType)
{
    /// <summary>In the language of whoever reads it.</summary>
    public static InvitedBusiness Of(
        Guid id,
        string name,
        string mainType,
        LocalizedText typeName,
        ICurrentLocale current
    ) => new(id, name, new(mainType, typeName.For(current.Reader, current.Locale)));
}
