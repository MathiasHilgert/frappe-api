namespace Sample;

internal static class Sample
{
#pragma warning disable CA1000 // The fixture proves that a justified pragma is accepted.
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1000",
        Justification = "Fixture for the suppression check."
    )]
    public static void Run() { }
#pragma warning restore CA1000
}
