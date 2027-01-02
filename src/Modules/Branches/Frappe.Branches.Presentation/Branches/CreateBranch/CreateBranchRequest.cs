using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Branches.CreateBranch.CreateBranch;

namespace Frappe.Branches.Presentation.Branches.CreateBranch;

/// <summary>A branch to start.</summary>
/// <param name="Name">What it is called, next to the name of its business. No other one that is not closed for good has
/// it.</param>
/// <param name="Locality">Its city or its town, by its code. Its country, its time zone and its currency come from
/// it.</param>
/// <param name="Type">How it is set up: a code of <c>/v1/branch-options</c>. This or <c>copyFrom</c>, and only
/// one.</param>
/// <param name="CopyFrom">
/// Another branch of the business, to take its type, what it offers, its tags, its week with the one that comes next,
/// and when its day ends. If its address is hidden, so is the one of the new branch. Never its name, its address, its
/// contact, its description, its dates nor its history.
/// </param>
internal sealed record CreateBranchRequest(
    [property: MapsTo<BranchName>] string Name,
    [property: MapsTo<LocalityCode>] string Locality,
    [property: MapsTo<BranchTypeCode>] string? Type = null,
    Guid? CopyFrom = null
)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var name = v.Field("name", BranchName.Create(Name));
        var locality = v.Field("locality", LocalityCode.Create(Locality));
        var source = v.Field("type", ReadSource());
        return v.Build(() => new Command(name, locality, source));
    }

    private Result<BranchSource> ReadSource()
    {
        if (CopyFrom is { } other)
            return Type is null ? new BranchSource.CopyOf(new(other)) : BranchErrors.TypeOrCopy;

        if (Type is null)
            return BranchErrors.TypeOrCopy;

        var type = BranchTypeCode.Create(Type);
        return type.IsSuccess ? new BranchSource.ByType(type.Value) : type.Error;
    }
}
