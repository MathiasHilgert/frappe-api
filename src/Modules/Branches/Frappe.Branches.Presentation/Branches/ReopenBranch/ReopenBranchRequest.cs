using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Branches.ReopenBranch.ReopenBranch;

namespace Frappe.Branches.Presentation.Branches.ReopenBranch;

/// <summary>How a branch comes back.</summary>
/// <param name="Name">Another name, when somebody took its own meanwhile. None to come back with the one it
/// had.</param>
internal sealed record ReopenBranchRequest([property: MapsTo<BranchName>] string? Name = null)
{
    public Result<Command> ToCommand(BranchId id)
    {
        var v = new RequestValidator();
        var name = Name is null ? null : v.Field("name", BranchName.Create(Name));
        return v.Build(() => new Command(id, name));
    }
}
