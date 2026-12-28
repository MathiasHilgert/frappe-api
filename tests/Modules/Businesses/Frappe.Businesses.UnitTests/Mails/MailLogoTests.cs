using Frappe.Businesses.Application.Mails;

namespace Frappe.Businesses.UnitTests.Mails;

/// <summary>Whose logo is on top of a mail.</summary>
public sealed class MailLogoTests
{
    [Test]
    public async Task BusinessWithALogo_WritesWithItsOwn()
    {
        byte[] png = [1, 2, 3];

        var mail = Write(BusinessBuilder.Mailed(logo: png));

        await Assert.That(mail.Images.Single().Png.ToArray()).IsEquivalentTo(png);
        await Assert.That(mail.Html!.ToString()).Contains("alt=\"La Esquina\"").And.DoesNotContain("alt=\"Frappé\"");
    }

    /// <summary>Whoever does not load images reads the name in its place, and it must not take them anywhere.</summary>
    [Test]
    public async Task NameThatIsAnAddress_IsNoLink_WhereTheLogoIsNotSeen()
    {
        var mail = Write(BusinessBuilder.Mailed(logo: [1]) with { Name = "gana.com" });

        await Assert.That(mail.Html!.ToString()).DoesNotContain("gana.com").And.Contains("alt=\"gana.");
    }

    [Test]
    public async Task BusinessWithoutOne_WritesWithTheOneOfFrappe()
    {
        var mail = Write(BusinessBuilder.Mailed());

        await Assert.That(mail.Images.Single().Png.Length).IsGreaterThan(100);
        await Assert.That(mail.Html!.ToString()).Contains("alt=\"Frappé\"").And.DoesNotContain("alt=\"La Esquina\"");
    }

    /// <summary>Both are called the same inside the mail, so the design shows whichever came.</summary>
    [Test]
    public async Task TheDesign_ShowsTheImageThatTravels()
    {
        var mail = Write(BusinessBuilder.Mailed(logo: [1]));

        await Assert.That(mail.Html!.ToString()).Contains($"src=\"cid:{mail.Images.Single().Id}\"");
    }

    private static Platform.Application.Abstractions.Notifications.Notification Write(MailedBusiness business) =>
        new BusinessMail(business, BusinessBuilder.Spanish, "Hola", "Algo pasó").To("ana@example.com");
}
