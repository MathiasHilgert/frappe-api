namespace Frappe.Platform.FeatureFlags.Internal;

/// <summary>
/// The services of the work that asks about a flag. OpenFeature keeps one provider for the life of the process and
/// hands it only plain values, so the scope of the question travels next to them.
/// </summary>
internal static class EvaluationScope
{
    private static readonly AsyncLocal<IServiceProvider?> _services = new();

    public static IServiceProvider Services
    {
        get => _services.Value ?? throw new InvalidOperationException("Flags are read only through IFeatureFlags.");
        set => _services.Value = value;
    }
}
