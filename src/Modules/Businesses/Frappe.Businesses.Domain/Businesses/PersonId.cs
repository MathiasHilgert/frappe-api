using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses;

/// <summary>Somebody with an account. Who they are is of the module that keeps the accounts: here there is only the id.</summary>
internal readonly record struct PersonId(Guid Value) : IValueObject<Guid>;
