using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Profiles.EditBranchProfile.EditBranchProfile;

namespace Frappe.Branches.Presentation.Profiles.EditBranchProfile;

/// <summary>
/// What to change of what a branch tells of itself, with the names it is read with. What is not sent stays as it is.
/// </summary>
internal sealed class EditBranchProfileRequest : PartialRequest
{
    /// <summary>The language it writes in.</summary>
    [MapsTo<Locale>]
    public string? Language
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

    /// <summary>Everything it says it has from now on, by the codes of <c>/v1/branch-options</c>.</summary>
    public IReadOnlyList<string>? Tags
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
        BranchProfileChanges changes = new()
        {
            Language = IsSent(nameof(Language)) ? v.Field("language", Locale.Create(Language)) : null,
            Description = IsSent(nameof(Description)) ? ReadDescription(v) : default,
            Tags = IsSent(nameof(Tags)) ? ReadTags(v) : null,
            Contact = IsSent(nameof(Contact)) ? Contact?.Read(v) ?? ContactChanges.InheritAll : new(),
        };
        return v.Build(() => new Command(id, changes));
    }

    private Change<Description> ReadDescription(RequestValidator v) =>
        Change<Description>.To(
            Description is null ? null : v.Field("description", Domain.Profiles.Description.Create(Description))
        );

    private IReadOnlyList<TagCode> ReadTags(RequestValidator v) =>
        Tags?.Count > BranchErrors.MaxTags
            ? v.Field("tags", Result.Failure<IReadOnlyList<TagCode>>(BranchErrors.TooManyTags))
            : v.Values("tags", Tags ?? [], TagCode.Create);
}
