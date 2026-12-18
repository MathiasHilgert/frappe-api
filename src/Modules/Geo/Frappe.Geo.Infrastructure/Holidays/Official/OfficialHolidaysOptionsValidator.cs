using Microsoft.Extensions.Options;

namespace Frappe.Geo.Infrastructure.Holidays.Official;

[OptionsValidator]
internal sealed partial class OfficialHolidaysOptionsValidator : IValidateOptions<OfficialHolidaysOptions>;
