using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;

namespace Frappe.Platform.Application.Abstractions.Notifications;

/// <summary>
/// The design of a mail, written in the class that composes it: <c>Html.Of($$"""&lt;h1&gt;{{title}}&lt;/h1&gt;""")</c>.
/// Whatever is put in a hole is encoded, so what somebody typed is read as text where text goes: between tags, or in an
/// attribute with quotes.
/// </summary>
/// <remarks>
/// Encoding is no help anywhere else. A value in an address goes through <see cref="Uri.EscapeDataString(string)"/>
/// first, and never makes its beginning. Nothing somebody typed goes in CSS, nor in an attribute with no quotes.
/// </remarks>
public sealed class Html
{
    private readonly string _markup;

    private Html(string markup) => _markup = markup;

    public static Html Of(Builder markup) => new(markup.ToString());

    public override string ToString() => _markup;

    /// <summary>What the compiler turns the text into: its fixed parts as they are, and every hole encoded.</summary>
    [InterpolatedStringHandler]
    public readonly ref struct Builder(int literalLength, int formattedCount)
    {
        private static readonly HtmlEncoder Encoder = HtmlEncoder.Create(UnicodeRanges.All);

        private readonly StringBuilder _markup = new(literalLength + (formattedCount * 16));

        public void AppendLiteral(string text) => _markup.Append(text);

        public void AppendFormatted(string? value) => _markup.Append(Encoder.Encode(value ?? string.Empty));

        /// <summary>A piece that is already a design of its own goes in as it is.</summary>
        public void AppendFormatted(Html piece)
        {
            ArgumentNullException.ThrowIfNull(piece);
            _markup.Append(piece._markup);
        }

        public override string ToString() => _markup.ToString();
    }
}
