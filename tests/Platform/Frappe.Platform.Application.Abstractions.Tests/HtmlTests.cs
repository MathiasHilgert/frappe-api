using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Platform.Application.Abstractions.Tests;

public sealed class HtmlTests
{
    [Test]
    public async Task WhatIsPutInAHole_IsReadAsText()
    {
        const string name = "<script>alert('x')</script> & \"Peña\"";

        var html = Html.Of($"<p title=\"{name}\">{name}</p>").ToString();

        await Assert.That(html).DoesNotContain("<script>").And.DoesNotContain("\"Peña\"");
        await Assert.That(html).StartsWith("<p title=\"&lt;script&gt;").And.EndsWith("</p>");
        await Assert.That(html).Contains("Peña");
    }

    [Test]
    public async Task PieceThatIsADesign_GoesInAsItIs_AndNothingIsLeftOut()
    {
        var piece = Html.Of($"<b>{"a&b"}</b>");

        await Assert.That(Html.Of($"<p>{piece}{(string?)null}</p>").ToString()).IsEqualTo("<p><b>a&amp;b</b></p>");
    }
}
