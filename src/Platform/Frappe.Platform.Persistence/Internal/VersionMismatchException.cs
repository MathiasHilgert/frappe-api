namespace Frappe.Platform.Persistence.Internal;

/// <summary>An aggregate about to be saved is not at the version the caller expected to change.</summary>
internal sealed class VersionMismatchException : InvalidOperationException
{
    public VersionMismatchException()
        : base("The aggregate is not at the expected version.") { }

    public VersionMismatchException(string message)
        : base(message) { }

    public VersionMismatchException(string message, Exception innerException)
        : base(message, innerException) { }
}
