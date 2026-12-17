namespace Frappe.Platform.Testing;

public sealed class SimulatedCrashException : Exception
{
    public SimulatedCrashException() { }

    public SimulatedCrashException(string message)
        : base(message) { }

    public SimulatedCrashException(string message, Exception innerException)
        : base(message, innerException) { }
}
