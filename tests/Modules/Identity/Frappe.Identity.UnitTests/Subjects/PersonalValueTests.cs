using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.UnitTests.Subjects;

public sealed class PersonalValueTests
{
    [Test]
    [Arguments(" Ana@Example.COM ", "ana@example.com")]
    [Arguments("ana+cafe@mail.example.com", "ana+cafe@mail.example.com")]
    public async Task Email_IsKeptWithoutCapitals(string typed, string kept) =>
        await Assert.That(Email.Create(typed).Value.Value).IsEqualTo(kept);

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("ana")]
    [Arguments("ana@")]
    [Arguments("@example.com")]
    [Arguments("ana@localhost")]
    [Arguments("ana@example.com.")]
    [Arguments("ana@exa mple.com")]
    [Arguments("ana@example.com, eva@example.com")]
    [Arguments("Ana <ana@example.com>")]
    [Arguments("ana@[127.0.0.1]")]
    [Arguments("\"ana\"@example.com")]
    [Arguments("ana@example.com\r\nBcc: eva@example.com")]
    [Arguments("ana\u200B@example.com")]
    [Arguments("ana\u00AD@example.com")]
    [Arguments("ana@exam\u3164ple.com")]
    [Arguments("ana@example.com\U000E0061")]
    public async Task WhatIsNotAnAddressAlone_IsNotAnEmail(string? typed) =>
        await Assert.That(Email.Create(typed).IsFailure).IsTrue();

    [Test]
    public async Task Email_HasAtMost254Characters()
    {
        var domain = string.Join('.', Enumerable.Repeat(new string('a', 60), 4));

        await Assert.That(Email.Create($"{new string('b', 10)}@{domain}").IsSuccess).IsTrue();
        await Assert.That(Email.Create($"{new string('b', 11)}@{domain}").IsFailure).IsTrue();
    }

    [Test]
    [Arguments("Martina")]
    [Arguments("  Gómez  ")]
    [Arguments("O'Brien-Núñez")]
    [Arguments("J.R.")]
    [Arguments("Ma. Laura")]
    [Arguments("李")]
    [Arguments("نیم\u200cفاصله")]
    [Arguments("Juan C. de Laura")]
    public async Task PersonName_IsWhatTheyWrite_WithoutTheSpacesAround(string typed) =>
        await Assert.That(PersonName.Create(typed).Value.Value).IsEqualTo(typed.Trim());

    [Test]
    [Arguments(null)]
    [Arguments("   ")]
    [Arguments("You won, see evil.com")]
    [Arguments("https://evil")]
    [Arguments("evil/win")]
    [Arguments("ana@example")]
    [Arguments("<b>Ana</b>")]
    [Arguments("Ana\nHi")]
    [Arguments("Call 0800")]
    [Arguments("Call ①②③")]
    [Arguments("Call \U0001D7CE\U0001D7D6")]
    [Arguments("evil\u2024com")]
    [Arguments("Ana \uD800")]
    [Arguments("evil\u3002com")]
    [Arguments("evil\uFF0Ecom")]
    [Arguments("evil.\u200Bcom")]
    [Arguments("evil.\u200Ccom")]
    [Arguments("Ana\u2028Hi")]
    [Arguments("\u3164")]
    [Arguments("\u200D")]
    [Arguments("Ana\u202EavE")]
    [Arguments("Ana\U000E0061")]
    public async Task NameThatCouldHoldALink_IsNotAName(string? typed) =>
        await Assert.That(PersonName.Create(typed).IsFailure).IsTrue();

    [Test]
    public async Task PersonName_HasAtMost80Characters()
    {
        await Assert.That(PersonName.Create(new string('a', 80)).IsSuccess).IsTrue();
        await Assert.That(PersonName.Create(new string('a', 81)).IsFailure).IsTrue();
    }

    [Test]
    [Arguments(9, false)]
    [Arguments(10, true)]
    [Arguments(128, true)]
    [Arguments(129, false)]
    public async Task Password_HasFrom10To128Characters_AndNoOtherRule(int length, bool valid)
    {
        await Assert.That(NewPassword.Create(new string('a', length)).IsSuccess).IsEqualTo(valid);
        await Assert
            .That(NewPassword.Create(string.Concat(Enumerable.Repeat("🫖", length))).IsSuccess)
            .IsEqualTo(valid);
    }

    [Test]
    public async Task Password_IsTheSame_HoweverTheKeyboardWritesItsAccents()
    {
        var composed = NewPassword.Create("contrase\u00f1a larga").Value;
        var decomposed = NewPassword.Create("contrasen\u0303a larga").Value;

        await Assert.That(composed.Value).IsEqualTo(decomposed.Value);
        await Assert.That(NewPassword.Create("0123456789\ud800").IsFailure).IsTrue();
        await Assert.That(NewPassword.Create(null).IsFailure).IsTrue();
    }

    [Test]
    public async Task NothingPersonal_IsWrittenInALog()
    {
        object[] values =
        [
            Email.Create("ana@example.com").Value,
            PersonName.Create("Ana").Value,
            NewPassword.Create("a long password").Value,
            new PasswordHash("$argon2id$..."),
            AddressToken.Create("a token").Value,
        ];

        await Assert
            .That(values.Select(value => value.ToString()!))
            .IsEquivalentTo(["***", "***", "***", "***", "***"]);
    }
}
