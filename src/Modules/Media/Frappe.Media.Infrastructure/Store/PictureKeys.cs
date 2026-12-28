using System.Globalization;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Media.Infrastructure.Store;

/// <summary>What the files of the current business are called, the same in private and in public.</summary>
internal sealed class PictureKeys(ICurrentPrincipal principal)
{
    /// <summary>The longest side of the copies that are made, in points.</summary>
    public const int Large = 512;

    public const int Small = 128;

    public string OfBusiness =>
        Of(
            principal.TenantId ?? throw new InvalidOperationException("Work that belongs to no tenant has no pictures.")
        );

    /// <summary>Everything of a tenant starts with it.</summary>
    public static string Of(TenantId tenant) => $"{tenant}/";

    public string Of(PictureId picture) => $"{OfBusiness}{picture.Value.ToString("D", CultureInfo.InvariantCulture)}/";

    public string Original(PictureId picture) => $"{Of(picture)}original";

    public string Copy(PictureId picture, int width) =>
        $"{Of(picture)}{width.ToString(CultureInfo.InvariantCulture)}.webp";
}
