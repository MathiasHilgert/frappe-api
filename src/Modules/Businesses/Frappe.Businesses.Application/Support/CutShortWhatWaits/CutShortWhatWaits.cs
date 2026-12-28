using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.CutShortWhatWaits;

/// <summary>Somebody else had the account of this person: nobody comes in by what may have been sent in their name.</summary>
/// <param name="PersonId">Whose account it is.</param>
/// <param name="GivenBackAt">What they sent since then is theirs, however late this is.</param>
[System]
internal sealed record CutShortWhatWaits(PersonId PersonId, DateTimeOffset GivenBackAt) : ICommand<Result>;
