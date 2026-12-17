using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Internal;

[OptionsValidator]
internal sealed partial class PersonalDataOptionsValidator : IValidateOptions<PersonalDataOptions>;
