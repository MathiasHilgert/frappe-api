using Frappe.Branches.Application.Holidays.AnswerHoliday;
using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Holidays.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Holidays.PublishHolidayAnswerTold;

/// <summary>Whoever listens does the same with it as with one that was just given.</summary>
internal sealed class HolidayAnswerToldPublisher : IPublisher<HolidayAnswerTold, HolidayAnsweredV1>
{
    public HolidayAnsweredV1 Map(HolidayAnswerTold domainEvent) =>
        HolidayAnsweredPublisher.Of(domainEvent.Holiday, domainEvent.BranchId, domainEvent.Answer);
}
