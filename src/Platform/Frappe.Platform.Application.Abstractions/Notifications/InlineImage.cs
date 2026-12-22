namespace Frappe.Platform.Application.Abstractions.Notifications;

/// <summary>
/// An image that travels with a mail, because many clients show none that they would have to fetch or that is written
/// in the design: <c>&lt;img src="cid:logo"&gt;</c> shows the one whose id is <c>logo</c>.
/// </summary>
/// <param name="Id">What the design calls it.</param>
/// <param name="Png">The image. A vector one is not shown everywhere.</param>
public sealed record InlineImage(string Id, ReadOnlyMemory<byte> Png)
{
    public const string ContentType = "image/png";

    /// <summary>Reads an image that ships with the code, next to the class that uses it.</summary>
    /// <typeparam name="T">A class of the folder the file is in.</typeparam>
    /// <param name="id">What the design calls it.</param>
    /// <param name="file">The name of the file.</param>
    public static InlineImage Of<T>(string id, string file)
    {
        var name = $"{typeof(T).Namespace}.{file}";
        using var stream = typeof(T).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException(
                $"The image '{name}' is not in {typeof(T).Assembly.GetName().Name}: include the file as an EmbeddedResource."
            );
        var png = new byte[stream.Length];
        stream.ReadExactly(png);
        return new(id, png);
    }
}
