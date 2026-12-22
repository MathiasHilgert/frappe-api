using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Addresses;

/// <summary>
/// How many calls of one operation a provider got in a day, for the whole platform. It holds a number and nothing of
/// what was asked: no address is kept.
/// </summary>
[NotAudited("A counter of calls to a provider: nobody changes it, asking does.")]
internal sealed class AddressUsage
{
    private AddressUsage(DateOnly day, string operation, string provider, int count)
    {
        Day = day;
        Operation = operation;
        Provider = provider;
        Count = count;
    }

    /// <summary>The day, in UTC.</summary>
    public DateOnly Day { get; }

    /// <summary>What was asked: a suggestion or a resolution.</summary>
    public string Operation { get; }

    /// <summary>The provider's name.</summary>
    public string Provider { get; }

    /// <summary>The calls so far.</summary>
    public int Count { get; private set; }
}
