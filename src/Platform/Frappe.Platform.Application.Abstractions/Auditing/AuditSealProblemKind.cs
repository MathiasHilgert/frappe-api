namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>What may be wrong with a seal, or with what it covers.</summary>
public enum AuditSealProblemKind
{
    /// <summary>There is no such seal, and there is one after it.</summary>
    Missing = 0,

    /// <summary>It is not signed with the key of the platform, or its text was changed.</summary>
    Signature = 1,

    /// <summary>It does not follow from the one before.</summary>
    Chain = 2,

    /// <summary>There are more entries than were sealed, or fewer.</summary>
    Count = 3,

    /// <summary>As many entries, and one says something else.</summary>
    Content = 4,

    /// <summary>What is personal in an entry is not what it was.</summary>
    Personal = 5,

    /// <summary>What was personal in an entry is gone, and nothing says why.</summary>
    Emptied = 6,

    /// <summary>What is personal in an entry cannot be read, so nobody can tell.</summary>
    Unreadable = 7,

    /// <summary>There is no copy of it outside the database.</summary>
    CopyMissing = 8,

    /// <summary>Its copy outside says something else.</summary>
    CopyDiffers = 9,

    /// <summary>There are copies outside of seals the database does not have.</summary>
    CopyAhead = 10,

    /// <summary>An entry says a day that is not of when it was written.</summary>
    Dated = 11,

    /// <summary>There are entries no seal will reach.</summary>
    Unsealed = 12,

    /// <summary>The database is not the one that was sealed, and nobody started again.</summary>
    Restored = 13,

    /// <summary>When somebody started again, seals of before did not hold.</summary>
    Before = 14,

    /// <summary>Somebody changed what the verification is let to see, so there may be more than it says.</summary>
    Hidden = 15,
}
