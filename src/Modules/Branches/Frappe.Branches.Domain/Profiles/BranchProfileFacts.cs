using Frappe.Branches.Domain.Options;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Profiles;

/// <summary>
/// What other modules hear of what a branch tells of itself, whole: whoever missed one hears it all in the next. Not its
/// contact, which may be of a person, nor its description.
/// </summary>
internal sealed record BranchProfileFacts(Locale Language, IReadOnlyList<TagCode> Tags);
