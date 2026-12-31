using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Branches.CreateBranch.CreateBranch;

namespace Frappe.Branches.Presentation.Branches.CreateBranch;

/// <summary>A branch to start.</summary>
/// <param name="Name">What it is called, next to the name of its business. No other one that is not closed for good has it.</param>
/// <param name="Type">How it is set up: a code of <c>/v1/branch-options</c>.</param>
/// <param name="Locality">Its city or its town, by its code. Its country, its time zone and its currency come from it.</param>
internal sealed record CreateBranchRequest(
    [property: MapsTo<BranchName>] string Name,
    [property: MapsTo<BranchTypeCode>] string Type,
    [property: MapsTo<LocalityCode>] string Locality
)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var name = v.Field("name", BranchName.Create(Name));
        var type = v.Field("type", BranchTypeCode.Create(Type));
        var locality = v.Field("locality", LocalityCode.Create(Locality));
        return v.Build(() => new Command(name, type, locality));
    }
}
