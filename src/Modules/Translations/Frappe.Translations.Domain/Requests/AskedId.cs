using Frappe.Platform.Domain;

namespace Frappe.Translations.Domain.Requests;

/// <summary>What whoever asks calls the request. It goes back in every answer.</summary>
internal readonly record struct AskedId(Guid Value) : IValueObject<Guid>;
