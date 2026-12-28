using Microsoft.Extensions.Options;

namespace Frappe.Media.Infrastructure;

[OptionsValidator]
internal sealed partial class MediaOptionsValidator : IValidateOptions<MediaOptions>;
