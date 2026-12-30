using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Branches.EditBranch.EditBranch;

namespace Frappe.Branches.Presentation.Branches.EditBranch;

/// <summary>What to change of a branch, with the names it is read with. What is not sent stays as it is.</summary>
internal sealed class EditBranchRequest : PartialRequest
{
    /// <summary>What it is called.</summary>
    [MapsTo<BranchName>]
    public string? Name
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>
    /// How it is set up: a code of <c>/v1/branch-options</c>. Nothing else changes with it. To or from one that has stops there
    /// is another route.
    /// </summary>
    [MapsTo<BranchTypeCode>]
    public string? Type
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Every way it serves from now on: <c>eatIn</c>, <c>pickup</c> and <c>delivery</c>.</summary>
    public IReadOnlyList<string>? Offers
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>The money it works in: one of those of its country.</summary>
    [MapsTo<CurrencyCode>]
    public string? Currency
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>The language it writes in.</summary>
    [MapsTo<Locale>]
    public string? Language
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Everything it says it has from now on, by the codes of <c>/v1/branch-options</c>.</summary>
    public IReadOnlyList<string>? Tags
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>What it tells of itself, in its language. Nothing to tell what its business tells.</summary>
    [MapsTo<Description>]
    public string? Description
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>The area it is in. With its city, it is all that others see while its address is hidden.</summary>
    [MapsTo<Neighbourhood>]
    public string? Neighbourhood
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Its unit inside the building.</summary>
    public string? Unit
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Its floor.</summary>
    public string? Floor
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>What it is inside of, such as a mall or a market.</summary>
    public string? InsideOf
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>
    /// Where its door is on the map, when the point it has is a little off: up to 300 metres from where it was put. Further than that it is
    /// another place, and is said with its address.
    /// </summary>
    public PointRequest? Point
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>How the public reaches it, where it is not as its business.</summary>
    public EditBranchContactRequest? Contact
    {
        get;
        init => field = Sent(value);
    }

    public Result<Command> ToCommand(BranchId id)
    {
        var v = new RequestValidator();
        BranchChanges changes = new()
        {
            Name = IsSent(nameof(Name)) ? v.Field("name", BranchName.Create(Name)) : null,
            Type = IsSent(nameof(Type)) ? v.Field("type", BranchTypeCode.Create(Type)) : null,
            Offers = IsSent(nameof(Offers)) ? ReadOffers(v) : null,
            Currency = IsSent(nameof(Currency)) ? v.Field("currency", CurrencyCode.Create(Currency)) : null,
            Language = IsSent(nameof(Language)) ? v.Field("language", Locale.Create(Language)) : null,
            Tags = IsSent(nameof(Tags)) ? ReadTags(v) : null,
            Neighbourhood = IsSent(nameof(Neighbourhood)) ? ReadNeighbourhood(v) : default,
            Unit = ReadLine(v, nameof(Unit), "unit", Unit, AddressLine.MaxUnit),
            Floor = ReadLine(v, nameof(Floor), "floor", Floor, AddressLine.MaxFloor),
            InsideOf = ReadLine(v, nameof(InsideOf), "insideOf", InsideOf, AddressLine.MaxInsideOf),
            Point = IsSent(nameof(Point)) ? ReadPoint(v) : null,
            Description = IsSent(nameof(Description)) ? ReadDescription(v) : default,
            Contact = IsSent(nameof(Contact)) ? Contact?.Read(v) ?? ContactChanges.InheritAll : new(),
        };
        return v.Build(() => new Command(id, changes));
    }

    private Change<Description> ReadDescription(RequestValidator v) =>
        Change<Description>.To(
            Description is null ? null : v.Field("description", Domain.Branches.Description.Create(Description))
        );

    private Change<Neighbourhood> ReadNeighbourhood(RequestValidator v) =>
        Change<Neighbourhood>.To(
            Neighbourhood is null ? null : v.Field("neighbourhood", Domain.Places.Neighbourhood.Create(Neighbourhood))
        );

    /// <summary>It is corrected and not taken away.</summary>
    private MapPoint ReadPoint(RequestValidator v) =>
        v.Field("point", MapPoint.Create(Point?.Latitude ?? double.NaN, Point?.Longitude ?? double.NaN));

    private Change<string> ReadLine(RequestValidator v, string property, string field, string? written, int max) =>
        IsSent(property)
            ? Change<string>.To(written is null ? null : v.Field(field, AddressLine.Create(written, max)))
            : default;

    /// <summary>There are three, so a list that is longer is one mistake, and is not looked into.</summary>
    private IReadOnlyList<Service> ReadOffers(RequestValidator v) =>
        Offers?.Count > Enum.GetValues<Service>().Length
            ? v.Field("offers", Result.Failure<IReadOnlyList<Service>>(ServiceCode.Unknown))
            : v.Values("offers", Offers ?? [], ServiceCode.Create);

    private IReadOnlyList<TagCode> ReadTags(RequestValidator v) =>
        Tags?.Count > BranchErrors.MaxTags
            ? v.Field("tags", Result.Failure<IReadOnlyList<TagCode>>(BranchErrors.TooManyTags))
            : v.Values("tags", Tags ?? [], TagCode.Create);
}
