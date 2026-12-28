using System.Globalization;
using Frappe.Media.Application.Pictures.GiveUpPicture;
using Frappe.Media.Application.Ports;
using Frappe.Media.Domain;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Messaging;

namespace Frappe.Media.Infrastructure;

/// <summary>Messages to this module that the stream holds until it is time.</summary>
internal sealed class PictureAlarm(IMessageScheduler scheduler) : IPictureAlarm
{
    public void GiveUp(PictureId picture, Revision revision, DateTimeOffset at) =>
        scheduler.Schedule(
            new PictureIsLate(picture.Value, revision.Value),
            at,
            picture.Value.ToString("D", CultureInfo.InvariantCulture)
        );
}
