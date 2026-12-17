using Frappe.Platform.Persistence;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Infrastructure.Persistence;

internal sealed class WidgetsConstraints : IConstraintErrors
{
    public const string UniqueName = "ux_widgets_name";

    public IReadOnlyDictionary<string, Error> Map { get; } =
        new Dictionary<string, Error>(StringComparer.Ordinal) { [UniqueName] = WidgetErrors.NameTaken };
}
