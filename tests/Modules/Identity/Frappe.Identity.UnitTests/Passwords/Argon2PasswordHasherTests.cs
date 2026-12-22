using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure.Passwords;

namespace Frappe.Identity.UnitTests.Passwords;

public sealed class Argon2PasswordHasherTests
{
    [Test]
    public async Task Hash_SaysHowItWasMade_AndIsNeverTheSameTwice()
    {
        var password = NewPassword.Create("una frase cualquiera").Value;
        Argon2PasswordHasher hasher = new();

        var one = (await hasher.HashAsync(password, CancellationToken.None)).Value;
        var another = (await hasher.HashAsync(password, CancellationToken.None)).Value;

        await Assert.That(one).StartsWith("$argon2id$v=19$m=19456,t=2,p=1$");
        await Assert.That(one.Split('$').Length).IsEqualTo(6);
        await Assert.That(one).IsNotEqualTo(another);
        await Assert.That(one).DoesNotContain(password.Value);
    }

    [Test]
    [Arguments("una frase cualquiera", true)]
    [Arguments("Una frase cualquiera", false)]
    [Arguments("otra", false)]
    public async Task OnlyThePassword_IsRight(string typed, bool isRight)
    {
        Argon2PasswordHasher hasher = new();
        var hash = await hasher.HashAsync(NewPassword.Create("una frase cualquiera").Value, CancellationToken.None);

        var verdict = await hasher.VerifyAsync(hash, TypedPassword.Create(typed).Value, CancellationToken.None);

        await Assert.That(verdict.IsRight).IsEqualTo(isRight);
        await Assert.That(verdict.Renewed).IsNull();
    }

    [Test]
    public async Task WithNoHash_NothingIsRight()
    {
        var typed = TypedPassword.Create("una frase").Value;

        var verdict = await new Argon2PasswordHasher().VerifyAsync(hash: null, typed, CancellationToken.None);

        await Assert.That(verdict.IsRight).IsFalse();
    }

    [Test]
    public async Task HashOfAnotherImplementation_WithAnotherCost_IsReadAndRenewed()
    {
        // Made by OpenSSL: "password" with the salt "somesalt12345678", 64 MiB, two passes, one lane.
        PasswordHash old = new(
            "$argon2id$v=19$m=65536,t=2,p=1$c29tZXNhbHQxMjM0NTY3OA$Hmk49RH516iPHGpKSdRGaFzi4/WOzzNeB5UJIKAgHbs"
        );
        Argon2PasswordHasher hasher = new();
        var typed = TypedPassword.Create("password").Value;

        var verdict = await hasher.VerifyAsync(old, typed, CancellationToken.None);
        var again = await hasher.VerifyAsync(verdict.Renewed, typed, CancellationToken.None);

        await Assert.That(verdict.IsRight).IsTrue();
        await Assert.That(verdict.Renewed!.Value).StartsWith("$argon2id$v=19$m=19456,t=2,p=1$");
        await Assert.That(again.IsRight).IsTrue();
    }
}
