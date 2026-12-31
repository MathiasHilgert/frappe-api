using System.Buffers;
using System.Text;

namespace Frappe.Platform.Application.Abstractions.Notifications;

/// <summary>
/// What somebody typed, in a mail of ours. A name such as <c>gana.com</c> would be made a link by whatever shows the mail,
/// under our own address: a space with no width after each of its signs leaves it as the text it is. So it does between the
/// digits of what may be a telephone.
/// </summary>
/// <remarks>It is for what is read as text. An address that is to be followed is never written this way.</remarks>
public static class Unlinked
{
    private const char NoWidthSpace = '\u200B';

    /// <summary>The digits of the shortest telephone. The year in the name of a place has fewer.</summary>
    private const int DigitsOfATelephone = 7;

    /// <summary>What ends a part of an address. The last three are dots too for whoever reads one.</summary>
    private static readonly SearchValues<char> Signs = SearchValues.Create(".:/@\u3002\uFF0E\uFF61");

    public static string Of(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        StringBuilder text = new(name.Length + 4);
        var mayBeCalled = name.Count(char.IsDigit) >= DigitsOfATelephone;
        for (var at = 0; at < name.Length; at++)
        {
            text.Append(name[at]);
            if (at + 1 == name.Length || char.IsWhiteSpace(name[at + 1]))
                continue;

            if (Signs.Contains(name[at]) || (mayBeCalled && char.IsDigit(name[at])))
                text.Append(NoWidthSpace);
        }

        return text.ToString();
    }
}
