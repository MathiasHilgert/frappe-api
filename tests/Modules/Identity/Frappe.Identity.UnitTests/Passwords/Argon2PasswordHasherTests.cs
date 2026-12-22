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
}
