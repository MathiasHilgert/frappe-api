using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>
/// Whether the platform can read the alphabet a body says it is written in. The framework takes one it does not know for a
/// mistake of the server.
/// </summary>
internal static class BodyEncoding
{
    public static Task RunAsync(HttpContext context, RequestDelegate next)
    {
        var type = context.Request.GetTypedHeaders().ContentType;
        if (type is null || !IsNamed(type))
            return next(context);

        if (Find(type.Charset) is not { } encoding)
        {
            context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
            return Task.CompletedTask;
        }

        // Many write it in quotes, or without its dash, and the framework reads neither.
        type.Encoding = encoding;
        context.Request.ContentType = type.ToString();
        return next(context);
    }

    /// <summary>Also when nothing comes after the equals sign.</summary>
    private static bool IsNamed(MediaTypeHeaderValue type) =>
        type.Parameters.Any(parameter => parameter.Name.Equals("charset", StringComparison.OrdinalIgnoreCase));

    private static Encoding? Find(StringSegment charset)
    {
        var name = HeaderUtilities.RemoveQuotes(charset);
        if (name.Equals("utf8", StringComparison.OrdinalIgnoreCase))
            return Encoding.UTF8;

        try
        {
            return Encoding.GetEncoding(name.ToString());
        }
        catch (Exception failure) when (failure is ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
