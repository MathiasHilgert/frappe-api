using Frappe.Media.Domain;
using Frappe.Media.Domain.Pictures;

namespace Frappe.Media.Application.Ports;

/// <summary>Wakes the module later. It is set with the unit of work, and only if that commits.</summary>
internal interface IPictureAlarm
{
    /// <summary>Whoever uses a picture is told by then, whatever happened to whoever prepares it.</summary>
    void GiveUp(PictureId picture, Revision revision, DateTimeOffset at);
}
