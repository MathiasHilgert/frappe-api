using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// A test server has no connection, so a request says where it connects from in a header only this filter reads. It
/// runs before the host's own pipeline, as the socket would.
/// </summary>
internal sealed class ConnectsFrom : IStartupFilter
{
    public const string Header = "Test-Connects-From";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            app.Use(
                (context, following) =>
                {
                    if (context.Request.Headers[Header] is [{ } address])
                        context.Connection.RemoteIpAddress = IPAddress.Parse(address);

                    return following(context);
                }
            );
            next(app);
        };
}
