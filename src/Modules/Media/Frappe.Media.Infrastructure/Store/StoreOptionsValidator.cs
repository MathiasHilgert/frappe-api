using Microsoft.Extensions.Options;

namespace Frappe.Media.Infrastructure.Store;

[OptionsValidator]
internal sealed partial class StoreOptionsValidator : IValidateOptions<StoreOptions>;
