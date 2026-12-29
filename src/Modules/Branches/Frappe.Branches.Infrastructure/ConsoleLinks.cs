using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Options;

namespace Frappe.Branches.Infrastructure;

/// <summary>The pages of the console that a mail of a branch opens.</summary>
internal sealed class ConsoleLinks(IOptions<ConsoleOptions> console) : IConsoleLinks
{
    public string Support => console.Value.Support;

    public Uri Branch(Guid business, BranchId branch) =>
        console.Value.At($"businesses/{business:D}/branches/{branch.Value:D}");
}
