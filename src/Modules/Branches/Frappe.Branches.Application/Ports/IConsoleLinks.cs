using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Ports;

/// <summary>Where a mail sends whoever reads it: the pages of the console, and support.</summary>
internal interface IConsoleLinks
{
    /// <summary>The address somebody writes to when something was not them.</summary>
    string Support { get; }

    /// <summary>The page of a branch.</summary>
    /// <param name="business">Its business.</param>
    /// <param name="branch">The branch.</param>
    Uri Branch(Guid business, BranchId branch);
}
