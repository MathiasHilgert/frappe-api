using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Creations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.RaiseCreationLimit;

/// <summary>Somebody runs more businesses than anybody may, and support lets them.</summary>
[System]
internal sealed record RaiseCreationLimit(PersonId PersonId, RaisedLimit Limit) : ICommand<Result>;
