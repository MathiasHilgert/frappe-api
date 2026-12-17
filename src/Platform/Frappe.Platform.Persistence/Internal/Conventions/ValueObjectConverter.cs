using System.Linq.Expressions;
using System.Reflection;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Frappe.Platform.Persistence.Internal.Conventions;

/// <summary>
/// Stores a value object as its primitive. A value object rebuilds through <c>FromStorage</c>, which does not
/// validate, so a stored value that no longer passes <c>Create</c> still loads; a typed id rebuilds through
/// its constructor.
/// </summary>
internal sealed class ValueObjectConverter<TValueObject, TValue>()
    : ValueConverter<TValueObject, TValue>(valueObject => valueObject.Value, Rebuild())
    where TValueObject : IValueObject<TValue>
{
    private const string FromStorage = "FromStorage";

    private static Expression<Func<TValue, TValueObject>> Rebuild()
    {
        var value = Expression.Parameter(typeof(TValue), "value");
        var factory = typeof(TValueObject).GetMethod(
            FromStorage,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
            [typeof(TValue)]
        );
        if (factory is not null)
            return Expression.Lambda<Func<TValue, TValueObject>>(Expression.Call(factory, value), value);

        var constructor = typeof(TValueObject).GetConstructor(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            [typeof(TValue)]
        )
            ?? throw new InvalidOperationException(
                $"{typeof(TValueObject).Name} needs a static FromStorage({typeof(TValue).Name}) method or a constructor taking it."
            );
        return Expression.Lambda<Func<TValue, TValueObject>>(Expression.New(constructor, value), value);
    }
}
