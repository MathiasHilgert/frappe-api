using System.Text;

namespace Frappe.Businesses.Application.Mails;

/// <summary>
/// What somebody typed, in a mail of ours. A name such as <c>gana.com</c> would be made a link by whatever shows the mail,
/// under our own address: a space with no width after each of its signs leaves it as the text it is.
/// </summary>
internal static class Unlinked
{
    private const char NoWidthSpace = '\u200B';

    public static string Of(string name)
    {
        StringBuilder text = new(name.Length + 4);
        for (var at = 0; at < name.Length; at++)
        {
            text.Append(name[at]);
            if (name[at] is '.' or ':' or '/' or '@' && at + 1 < name.Length && !char.IsWhiteSpace(name[at + 1]))
                text.Append(NoWidthSpace);
        }

        return text.ToString();
    }
}
