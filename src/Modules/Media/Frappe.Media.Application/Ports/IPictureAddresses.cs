using Frappe.Media.Domain.Pictures;

namespace Frappe.Media.Application.Ports;

/// <summary>How the files that everybody sees are named. Nobody outside of this module knows.</summary>
internal interface IPictureAddresses
{
    PictureAddresses Of(PictureId picture);
}
