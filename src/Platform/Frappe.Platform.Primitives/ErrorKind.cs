namespace Frappe.Platform.Primitives;

/// <summary>The closed set of expected failures. Each kind maps to one HTTP status.</summary>
public enum ErrorKind
{
    /// <summary>Invalid input (400).</summary>
    Validation = 0,

    /// <summary>Does not exist, or the caller may not see it (404).</summary>
    NotFound = 1,

    /// <summary>The current state does not allow the operation, or a concurrent change was detected (409).</summary>
    Conflict = 2,

    /// <summary>A business rule is violated (422).</summary>
    BusinessRule = 3,

    /// <summary>A required dependency is down (503).</summary>
    Unavailable = 4,
}
