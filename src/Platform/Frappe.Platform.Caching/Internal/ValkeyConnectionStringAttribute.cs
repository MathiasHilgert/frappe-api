using System.ComponentModel.DataAnnotations;
using StackExchange.Redis;

namespace Frappe.Platform.Caching.Internal;

/// <summary>A connection string the client can read, with at least one address. The message never repeats it: it holds a password.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class ValkeyConnectionStringAttribute()
    : ValidationAttribute("{0} must be a Valkey address, such as 'valkey:6379,password=...'.")
{
    public override bool IsValid(object? value)
    {
        try
        {
            return value is string text && ConfigurationOptions.Parse(text).EndPoints.Count > 0;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
