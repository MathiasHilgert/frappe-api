using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;

namespace Frappe.Platform.Application.Abstractions.Notifications;

/// <summary>
/// The design of a mail, written in the class that composes it. Whatever is put in a hole of the text is encoded, so a
/// name somebody typed is only ever read as text: <c>Html.Of($$"""&lt;h1&gt;{{title}}&lt;/h1&gt;""")</c>.
/// </summary>
public sealed class Html
{
    private readonly string _markup;

    private Html(string markup) => _markup = markup;

    public static Html Of(Builder markup) => new(markup.ToString());

    public override string ToString() => _markup;

    /// <summary>What the compiler turns the text into: its fixed parts as they are, and every hole encoded.</summary>
    [InterpolatedStringHandler]
    public readonly struct Builder(int literalLength, int formattedCount) : IEquatable<Builder>
    {
        private static readonly HtmlEncoder Encoder = HtmlEncoder.Create(UnicodeRanges.All);

        private readonly StringBuilder _markup = new(literalLength + (formattedCount * 16));

        public static bool operator ==(Builder left, Builder right) => left.Equals(right);

        public static bool operator !=(Builder left, Builder right) => !left.Equals(right);

        public void AppendLiteral(string text) => _markup.Append(text);

        public void AppendFormatted(string? value) => _markup.Append(Encoder.Encode(value ?? string.Empty));

        /// <summary>A piece that is already a design of its own goes in as it is.</summary>
        public void AppendFormatted(Html piece)
        {
            ArgumentNullException.ThrowIfNull(piece);
            _markup.Append(piece._markup);
        }

        public bool Equals(Builder other) => ReferenceEquals(_markup, other._markup);

        public override bool Equals(object? obj) => obj is Builder other && Equals(other);

        public override int GetHashCode() => _markup.GetHashCode();

        public override string ToString() => _markup.ToString();
    }
}
