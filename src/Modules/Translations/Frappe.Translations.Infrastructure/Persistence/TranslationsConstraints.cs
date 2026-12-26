using Frappe.Platform.Persistence;
using Frappe.Platform.Primitives;
using Frappe.Translations.Domain.Requests;

namespace Frappe.Translations.Infrastructure.Persistence;

internal sealed class TranslationsConstraints : IConstraintErrors
{
    public const string OneRequestPerSubject = "ux_requests_subject";

    public IReadOnlyDictionary<string, Error> Map { get; } =
        new Dictionary<string, Error>(StringComparer.Ordinal) { [OneRequestPerSubject] = RequestErrors.AlreadyWaiting };
}
