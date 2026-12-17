using System.Reflection;
using Frappe.Platform.Domain;

namespace Frappe.ArchitectureTests;

/// <summary>A personal value is written out only by the code that asks for it by name.</summary>
public sealed class PersonalDataTests
{
    private const string Secret = "ada.lovelace@example.com";

    public static IEnumerable<Type> PersonalTypes() =>
        FrappeAssemblies
            .All.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsDefined(typeof(PersonalAttribute), inherit: false));

    [Test]
    public async Task ReferenceModule_DeclaresAPersonalValueObject() => await Assert.That(PersonalTypes()).IsNotEmpty();

    [Test]
    [MethodDataSource(nameof(PersonalTypes))]
    public async Task PersonalValue_NeverShowsItself_AloneNorInsideARecord(Type type)
    {
        var value = type.GetMethod(
                    "FromStorage",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                    [typeof(string)]
                )!
            .Invoke(null, [Secret]);

        await Assert.That(value!.ToString()).DoesNotContain("ada");
        await Assert.That(new Envelope(value).ToString()).DoesNotContain("ada");
        await Assert.That($"{value}").DoesNotContain("ada");
    }

    private sealed record Envelope(object Content);
}
