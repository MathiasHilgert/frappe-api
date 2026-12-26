namespace Frappe.Translations.Domain.Texts;

/// <summary>Why there is no translation to a language.</summary>
internal enum FailureReason
{
    /// <summary>The provider does not answer now. Later it may.</summary>
    Unavailable = 0,

    /// <summary>Nobody translates this text to that language.</summary>
    NotSupported = 1,

    /// <summary>The provider does not take the text. It will not later either.</summary>
    Rejected = 2,

    /// <summary>There is no room for more calls now. There will be in a moment, so it is no failure of the text.</summary>
    Busy = 3,
}
