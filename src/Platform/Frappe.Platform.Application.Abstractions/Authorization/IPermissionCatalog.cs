namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>Every permission declared by the loaded modules.</summary>
public interface IPermissionCatalog
{
    IReadOnlyList<PermissionDescriptor> Permissions { get; }
}
