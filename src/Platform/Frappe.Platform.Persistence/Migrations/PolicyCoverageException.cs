namespace Frappe.Platform.Persistence.Migrations;

/// <summary>A database object is not protected the way tenant isolation requires.</summary>
public sealed class PolicyCoverageException : Exception
{
    public PolicyCoverageException() { }

    public PolicyCoverageException(string message)
        : base(message) { }

    public PolicyCoverageException(string message, Exception innerException)
        : base(message, innerException) { }
}
