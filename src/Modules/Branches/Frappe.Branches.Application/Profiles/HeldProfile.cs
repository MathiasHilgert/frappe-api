using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;

namespace Frappe.Branches.Application.Profiles;

/// <summary>A profile that is about to change, with what its rules ask of its branch.</summary>
/// <param name="Profile">The profile, with its row held.</param>
/// <param name="Branch">Its branch, to look at.</param>
/// <param name="Today">The day of work it is there.</param>
/// <param name="Now">The instant.</param>
internal sealed record HeldProfile(BranchProfile Profile, Branch Branch, DateOnly Today, DateTimeOffset Now);
