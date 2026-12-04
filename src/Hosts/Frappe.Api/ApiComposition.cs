namespace Frappe.Api;

/// <summary>What the Api host serves: the routes of every module it composes, and its own.</summary>
public static class ApiComposition
{
    /// <summary>Maps the host's routes on <paramref name="app"/>.</summary>
    public static WebApplication MapFrappeApi(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Liveness only: the process is up and serving. It reads nothing, so it never fails because a dependency is down.
        app.MapGet("/health", () => TypedResults.Ok());
        return app;
    }
}
