using Frappe.Platform.Triggers;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>Keeps the lines of an attempt until it is known how the command ended.</summary>
internal sealed class OperatorOutput : IOperatorOutput
{
    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines => _lines;

    public void WriteLine(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        _lines.Add(line);
    }
}
