using Frappe.Branches.Domain.Branches;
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
        };
        return v.Build(() => new Command(id, changes));
    }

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
