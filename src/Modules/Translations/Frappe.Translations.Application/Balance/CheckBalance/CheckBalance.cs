using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Translations.Application.Balance.CheckBalance;

/// <summary>Measures how much of what the account of the translator may do is used. It has no tenant.</summary>
[System]
internal sealed record CheckBalance(DateTimeOffset At) : ICommand<Result>;
