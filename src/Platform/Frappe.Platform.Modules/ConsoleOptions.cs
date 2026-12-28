namespace Frappe.Platform.Modules;

/// <summary>Where the mails send whoever reads them, whichever module writes them: the console, and support.</summary>
public sealed class ConsoleOptions
{
    public const string Section = "Console";

    /// <summary>
    /// The address of the console, ending in a slash. A code or a token travels in the links to it, so it is HTTPS
    /// everywhere but in the machine of a developer.
    /// </summary>
    public Uri? Address { get; init; }

    /// <summary>The address somebody writes to when something of their account or of their business was not them.</summary>
    public string Support { get; init; } = "support@frappe.la";

    /// <summary>The address of a page of the console.</summary>
    /// <param name="page">
    /// The page below the console, without a slash at its start. A secret goes after its <c>#</c>. One that would leave the
    /// console is a mistake of the code, and throws.
    /// </param>
    public Uri At(string page)
    {
        var console = Address
            ?? throw new InvalidOperationException($"{Section}:{nameof(Address)} is not set: call LinksToConsole.");
        Uri address = new(console, page);
        return console.IsBaseOf(address)
            ? address
            : throw new ArgumentException("The page is not below the console.", nameof(page));
    }
}
