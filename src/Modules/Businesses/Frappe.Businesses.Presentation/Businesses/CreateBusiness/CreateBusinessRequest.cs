using System.Globalization;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Businesses.Application.Businesses.CreateBusiness.CreateBusiness;

namespace Frappe.Businesses.Presentation.Businesses.CreateBusiness;

/// <summary>A business to create.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="MainType">What it is above all: a code of <c>/v1/business-types</c>.</param>
/// <param name="OtherTypes">What else it is: up to two more codes.</param>
/// <param name="Language">The language it writes in; without it, the one of the request.</param>
/// <param name="Phrase">The line under its name.</param>
/// <param name="Description">What it tells of itself.</param>
/// <param name="Contact">How the public reaches it.</param>
internal sealed record CreateBusinessRequest(
    [property: MapsTo<BusinessName>] string Name,
    [property: MapsTo<BusinessTypeCode>] string MainType,
    IReadOnlyList<string>? OtherTypes = null,
    [property: MapsTo<Locale>] string? Language = null,
    [property: MapsTo<Phrase>] string? Phrase = null,
    [property: MapsTo<Description>] string? Description = null,
    ContactRequest? Contact = null
)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var name = v.Field("name", BusinessName.Create(Name));
        var types = ReadTypes(v);
        var language = Language is null ? null : v.Field("language", Locale.Create(Language));
        var phrase = Phrase is null ? null : v.Field("phrase", Domain.Profiles.Phrase.Create(Phrase));
        var description = Description is null
            ? null
            : v.Field("description", Domain.Profiles.Description.Create(Description));
        var contact = Contact?.Read(v) ?? new ContactDetails();
        return v.Build(() => new Command(name, types!, language, phrase, description, contact));
    }

    /// <summary>
    /// All of them together are judged only when each one is a code: one mistake is told once. A list that is too long is
    /// not looked into, or a body of a megabyte would be answered with a mistake for each thing in it.
    /// </summary>
    private TypesChosen? ReadTypes(RequestValidator v)
    {
        var main = BusinessTypeCode.Create(MainType);
        v.Field("mainType", main);
        if (OtherTypes?.Count > TypesChosen.MaxOthers)
            return v.Field("otherTypes", Result.Failure<TypesChosen>(TypesChosen.TooMany));

        Result<BusinessTypeCode>[] others = [.. (OtherTypes ?? []).Select(BusinessTypeCode.Create)];
        foreach (var (index, other) in others.Index())
            v.Field(string.Create(CultureInfo.InvariantCulture, $"otherTypes[{index}]"), other);

        return main.IsSuccess && others.All(other => other.IsSuccess)
            ? v.Field("otherTypes", TypesChosen.Create(main.Value, [.. others.Select(other => other.Value)]))
            : null;
    }
}
