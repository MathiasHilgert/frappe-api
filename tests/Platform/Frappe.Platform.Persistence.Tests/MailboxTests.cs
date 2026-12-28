namespace Frappe.Platform.Persistence.Tests;

public sealed class MailboxTests
{
    [Test]
    [Arguments("ana+shop@example.com", "ana@example.com")]
    [Arguments("+ana@example.com", "+ana@example.com")]
    [Arguments("ana@example.com", "ana@example.com")]
    [Arguments("a.na@example.com", "a.na@example.com")]
    [Arguments("a.n.a+shop@gmail.com", "ana@gmail.com")]
    [Arguments("a.na@googlemail.com", "ana@gmail.com")]
    [Arguments("a.na@ｇｍａｉｌ.com", "ana@gmail.com")]
    [Arguments("ana@münchen.example", "ana@xn--mnchen-3ya.example")]
    [Arguments("ana@..", "ana@..")]
    [Arguments("nobody", "nobody")]
    public async Task Address_IsTheMailboxItEndsUpIn(string typed, string mailbox) =>
        await Assert.That(Mailbox.Of(typed)).IsEqualTo(mailbox);
}
