using Frappe.Platform.Domain;

namespace Frappe.Translations.Domain.Requests;

internal readonly record struct TranslationRequestId(Guid Value) : IValueObject<Guid>
{
    public static TranslationRequestId New() => new(Guid.CreateVersion7());
}
