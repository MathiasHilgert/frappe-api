using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Translations.Application.Requests;

/// <summary>Module-private: it is time to translate a request, unless another took its place since.</summary>
[InternalMessage("request.due")]
internal sealed record RequestDue(Guid RequestId, long Revision) : IInternalMessage;
