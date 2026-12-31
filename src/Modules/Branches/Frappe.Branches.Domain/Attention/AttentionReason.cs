namespace Frappe.Branches.Domain.Attention;

/// <summary>What a branch needs that its owner may not know.</summary>
internal enum AttentionReason
{
    /// <summary>It works, and nobody can call nor write to it: its business took away what it inherited.</summary>
    NoContact = 0,

    /// <summary>It is a food truck that works and goes nowhere any more.</summary>
    NoStopsAhead = 1,

    /// <summary>It was closed for a while with no last day, and it has been a long while.</summary>
    ClosedWithoutEnd = 2,

    /// <summary>It was begun a long time ago and never put in service.</summary>
    LongInPreparation = 3,
}
