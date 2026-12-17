namespace Frappe.Platform.FeatureFlags.Internal;

/// <summary>What the evaluation context says about the current work, for whatever provider reads it.</summary>
internal static class EvaluationKeys
{
    public const string Tenant = "tenantId";

    public const string User = "userId";
}
