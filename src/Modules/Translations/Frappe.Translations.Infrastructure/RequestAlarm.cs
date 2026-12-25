using Frappe.Platform.Messaging;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Application.Requests;
using Frappe.Translations.Domain.Requests;

namespace Frappe.Translations.Infrastructure;

/// <summary>A message to this module that the stream holds until the request is due.</summary>
internal sealed class RequestAlarm(IMessageScheduler scheduler) : IRequestAlarm
{
    public void Set(TranslationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        scheduler.Schedule(
            new RequestDue(request.Id.Value, request.Revision.Value),
            request.DueAt,
            request.Id.Value.ToString("D")
        );
    }
}
