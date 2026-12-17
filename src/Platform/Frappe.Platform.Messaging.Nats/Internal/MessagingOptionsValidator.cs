using Microsoft.Extensions.Options;

namespace Frappe.Platform.Messaging.Nats.Internal;

[OptionsValidator]
internal sealed partial class MessagingOptionsValidator : IValidateOptions<MessagingOptions>;
