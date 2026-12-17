using Microsoft.Extensions.Options;

namespace Frappe.Platform.Messaging.Nats.Internal;

[OptionsValidator]
internal sealed partial class NatsOptionsValidator : IValidateOptions<NatsOptions>;
