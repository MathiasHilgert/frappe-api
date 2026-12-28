namespace Frappe.Businesses.Domain.Businesses;

/// <summary>What an owner is among the owners.</summary>
internal enum OwnerRole
{
    /// <summary>One of them.</summary>
    Owner = 0,

    /// <summary>The one above the others: there is always exactly one.</summary>
    PrimaryOwner = 1,
}
