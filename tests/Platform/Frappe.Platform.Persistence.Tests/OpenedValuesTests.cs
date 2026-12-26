using Frappe.Platform.Persistence.Internal.Personal;

namespace Frappe.Platform.Persistence.Tests;

public sealed class OpenedValuesTests
{
    private const string Property = "Email";

    private readonly object _entity = new();
    private readonly OpenedValues _opened = new();

    [Test]
    public async Task ValueThatWasOpened_IsKnown_ForItsEntityAlone()
    {
        _opened.Remember(_entity, Property, "k1:one", "ana");

        await Assert.That(_opened.Gave(_entity, Property, "k1:one", "ana")).IsTrue();
        await Assert.That(_opened.Gave(new object(), Property, "k1:one", "ana")).IsFalse();
    }

    /// <summary>Whatever is not exactly what was read has to be decrypted: a row that was moved or changed is found there.</summary>
    [Test]
    [Arguments("Phone", "k1:one", "ana")]
    [Arguments(Property, "k1:two", "ana")]
    [Arguments(Property, "k1:one", "bea")]
    public async Task AnythingElse_IsNotKnown(string property, string ciphertext, string plaintext)
    {
        _opened.Remember(_entity, Property, "k1:one", "ana");

        await Assert.That(_opened.Gave(_entity, property, ciphertext, plaintext)).IsFalse();
    }
}
