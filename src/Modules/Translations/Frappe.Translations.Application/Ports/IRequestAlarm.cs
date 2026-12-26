using Frappe.Translations.Domain.Requests;

namespace Frappe.Translations.Application.Ports;

/// <summary>Wakes the module when a request is due. It is set with the unit of work, and only if that commits.</summary>
internal interface IRequestAlarm
{
    void Set(TranslationRequest request);
}
