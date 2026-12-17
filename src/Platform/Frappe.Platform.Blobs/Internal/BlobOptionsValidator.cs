using Microsoft.Extensions.Options;

namespace Frappe.Platform.Blobs.Internal;

[OptionsValidator]
internal sealed partial class BlobOptionsValidator : IValidateOptions<BlobOptions>;
