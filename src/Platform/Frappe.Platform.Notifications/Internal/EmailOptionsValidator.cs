using Microsoft.Extensions.Options;

namespace Frappe.Platform.Notifications.Internal;

[OptionsValidator]
internal sealed partial class EmailOptionsValidator : IValidateOptions<EmailOptions>;
