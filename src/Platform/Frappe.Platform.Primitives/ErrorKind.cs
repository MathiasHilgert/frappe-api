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

    /// <summary>It is too soon to do it again (429). The error says how long to wait.</summary>
    TooSoon = 5,

    /// <summary>The caller may do the operation, and not the part of it they ask for (403).</summary>
    Forbidden = 6,
}
