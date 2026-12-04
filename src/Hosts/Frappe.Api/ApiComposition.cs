namespace Frappe.Api;

/// <summary>What the Api host serves: the routes of every module it composes, and its own.</summary>
public static class ApiComposition
{
    /// <summary>
    /// Adds the services of every module the host composes, and makes the container validate every registration and its scopes when it is
    /// built, in every environment, so a wrong registration fails at startup (S6).
    /// </summary>
    public static WebApplicationBuilder AddFrappeApi(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Host.UseDefaultServiceProvider(options =>
        {
            options.ValidateOnBuild = true;
            options.ValidateScopes = true;
        });
        ApiModules.All.AddTo(builder);
        return builder;
    }

    /// <summary>Maps the host's routes, then those of every module it composes, on <paramref name="app"/>.</summary>
    public static WebApplication MapFrappeApi(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Liveness only: the process is up and serving. It reads nothing, so it never fails because a dependency is down.
        app.MapGet("/health", () => TypedResults.Ok());
        ApiModules.All.MapTo(app);
        return app;
    }
}
