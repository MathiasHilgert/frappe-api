using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.UndoTakeover;

/// <summary>Support undoes what somebody did in the business of the work with the account of its primary owner.</summary>
[System]
internal sealed record UndoTakeover(PersonId PersonId) : ICommand<Result<TakeoverUndone>>;
