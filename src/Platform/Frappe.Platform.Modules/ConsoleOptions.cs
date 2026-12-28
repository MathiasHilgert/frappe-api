namespace Frappe.Platform.Modules;

/// <summary>Where the console is. The buttons of the mails go there, whichever module sends them.</summary>
public sealed class ConsoleOptions
{
    public const string Section = "Console";

    /// <summary>
    /// The address of the console, ending in a slash. A code or a token travels in the links to it, so it is HTTPS
    /// everywhere but in the machine of a developer.
    /// </summary>
    public Uri? Address { get; init; }

    /// <summary>The address of a page of the console.</summary>
    /// <param name="page">The page below the console, without a slash at its start. A secret goes after its <c>#</c>.</param>
    public Uri At(string page) =>
        new(
            Address
                ?? throw new InvalidOperationException($"{Section}:{nameof(Address)} is not set: call LinksToConsole."),
            page
        );
}
