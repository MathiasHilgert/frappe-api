// The violation of the one in-house analyzer that only applies to Presentation, where subscribers live. The runner
// builds this file in a scratch module and expects the diagnostic below; nothing here is ever part of the solution.
using Frappe.Platform.Messaging;

namespace Frappe.Sample.Presentation;

// FRAPPE1007: an error code written as a literal, so nothing proves that it exists.
[AlreadyHandled("sample.thing.already_done")]
internal sealed class LiteralCode;
