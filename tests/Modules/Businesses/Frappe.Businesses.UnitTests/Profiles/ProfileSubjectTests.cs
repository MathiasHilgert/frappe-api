using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.UnitTests.Profiles;

public sealed class ProfileSubjectTests
{
    [Test]
    [Arguments(nameof(ProfileText.Phrase))]
    [Arguments(nameof(ProfileText.Description))]
    public async Task Subject_SaysWhichTextOfWhichBusinessItIs(string name)
    {
        var (text, business) = (Enum.Parse<ProfileText>(name), BusinessId.New());

        await Assert.That(ProfileSubject.Read(ProfileSubject.Of(text, business))).IsEqualTo((text, business));
    }

    [Test]
    [Arguments("widgets.widget.description:0199a7b0-0000-7000-8000-000000000000")]
    [Arguments("businesses.profile.phrase:7")]
    [Arguments("")]
    public async Task SubjectOfSomebodyElse_IsNone(string subject) =>
        await Assert.That(ProfileSubject.Read(subject)).IsNull();
}
