using System.Reflection;
using Frappe.Platform.Contracts;
using Frappe.Platform.Domain;

namespace Frappe.ArchitectureTests;

/// <summary>A personal value is written out only by the code that asks for it by name.</summary>
public sealed class PersonalDataTests
{
    private const string Secret = "ada.lovelace@example.com";

    /// <summary>
    /// What is stored of a value of several parts is not any text: here is one with the secret in it.
    /// </summary>
    private static readonly Dictionary<string, string> OfSeveralParts = new(StringComparer.Ordinal)
    {
        ["Frappe.Branches.Domain.Places.Address"] = $"1\n{Secret}\n{Secret}\n\n{Secret}\n\n{Secret}\n\n\nby_hand",
        ["Frappe.Branches.Domain.Places.StopPlace"] = $"1\n{Secret}\n{Secret}\n\n",
    };

    public static IEnumerable<Type> PersonalTypes() =>
        FrappeAssemblies
            .All.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsDefined(typeof(PersonalAttribute), inherit: false));

    public static IEnumerable<Type> PersonalContracts() =>
        FrappeAssemblies
            .All.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsDefined(typeof(PersonalDataAttribute), inherit: false));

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
            .Invoke(null, [OfSeveralParts.GetValueOrDefault(type.FullName!, Secret)]);

        await Assert.That(value!.ToString()).DoesNotContain("ada");
        await Assert.That(new Envelope(value).ToString()).DoesNotContain("ada");
        await Assert.That($"{value}").DoesNotContain("ada");
    }

    [Test]
    [MethodDataSource(nameof(PersonalContracts))]
    public async Task WhatAFacadeAnswersOfAPerson_NeverShowsItself(Type type)
    {
        var constructor = type.GetConstructors().Single();
        var value = constructor.Invoke([
            .. constructor
                .GetParameters()
                .Select(parameter =>
                    parameter.ParameterType == typeof(string)
                        ? Secret
                        : Activator.CreateInstance(parameter.ParameterType)
                ),
        ]);

        await Assert.That(value.ToString()).DoesNotContain("ada");
    }

    private sealed record Envelope(object Content);
}
