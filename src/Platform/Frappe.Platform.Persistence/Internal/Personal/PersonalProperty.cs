using System.Collections.Concurrent;
using System.Reflection;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Conventions;

namespace Frappe.Platform.Persistence.Internal.Personal;

/// <summary>A property of an entity whose type is a value object marked <see cref="PersonalAttribute"/>.</summary>
internal sealed class PersonalProperty
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static readonly ConcurrentDictionary<Type, IReadOnlyList<PersonalProperty>> Cache = new();

    private readonly PropertyInfo _property;
    private readonly FieldInfo? _backingField;
    private readonly MethodInfo _fromStorage;

    private PersonalProperty(PropertyInfo property)
    {
        var type = property.PropertyType;
        if (ValueObjectConventions.ValueTypeOf(type) != typeof(string))
        {
            throw new InvalidOperationException(
                $"{property.DeclaringType!.Name}.{property.Name}: a [Personal] value object must be an IValueObject<string>."
            );
        }

        _property = property;
        _backingField = property.DeclaringType!.GetField($"<{property.Name}>k__BackingField", Members);
        _fromStorage = type.GetMethod(
            "FromStorage",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
            [typeof(string)]
        ) ?? throw new InvalidOperationException($"{type.Name} needs a static FromStorage(string) method.");
        if (property.SetMethod is null && _backingField is null)
        {
            throw new InvalidOperationException(
                $"{property.DeclaringType.Name}.{property.Name} needs a setter (it may be private) so it can be loaded."
            );
        }
    }

    public string Name => _property.Name;

    public PropertyInfo Property => _property;

    public static IReadOnlyList<PersonalProperty> Of(Type entity) =>
        Cache.GetOrAdd(entity, static type =>
            [
                .. type.GetProperties(Members)
                    .Where(property => property.PropertyType.IsDefined(typeof(PersonalAttribute), inherit: false))
                    .Select(property => new PersonalProperty(
                        property.DeclaringType!.GetProperty(property.Name, Members)!
                    )),
            ]
        );

    public string? Read(object entity) => ((IValueObject<string>?)_property.GetValue(entity))?.Value;

    public void Write(object entity, string? value)
    {
        var valueObject = value is null ? null : _fromStorage.Invoke(null, [value]);
        if (_property.SetMethod is not null)
            _property.SetValue(entity, valueObject);
        else
            _backingField!.SetValue(entity, valueObject);
    }
}
