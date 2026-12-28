using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests;

/// <summary>A business as a test needs it, with everything it does not say filled in.</summary>
internal static class BusinessBuilder
{
    public static readonly DateTimeOffset Now = new(2027, 1, 4, 15, 0, 0, TimeSpan.Zero);

    public static readonly Locale Spanish = Locale.Create("es").Value;

    public static BusinessTypeCode Type(string code) => BusinessTypeCode.Create(code).Value;

    public static TypesChosen Types(string main, params string[] others) =>
        TypesChosen.Create(Type(main), [.. others.Select(Type)]).Value;

    public static Profile Profile(BusinessId id, string name = "La Esquina") =>
        Domain.Profiles.Profile.Of(
            id,
            new(BusinessName.Create(name).Value, Types("restaurant", "bar"), Spanish, null, null, new ContactDetails())
        );
}
