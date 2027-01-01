using Frappe.Branches.Contracts.Data;
using Frappe.Branches.Domain.Profiles;

namespace Frappe.Branches.Application.Profiles;

/// <summary>Turns what a branch tells of itself into the plain values that leave the module.</summary>
internal static class PublishedProfile
{
    public static BranchProfileData Of(BranchProfileFacts profile) =>
        new(profile.Language.Value, [.. profile.Tags.Select(tag => tag.Value)]);
}
