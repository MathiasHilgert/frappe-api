namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>Stands for a transient database failure, which the retry strategy retries.</summary>
internal sealed class TransientFailureException : Exception
{
    public TransientFailureException()
        : base("A transient failure.") { }

    public TransientFailureException(string message)
        : base(message) { }

    public TransientFailureException(string message, Exception innerException)
        : base(message, innerException) { }
}
