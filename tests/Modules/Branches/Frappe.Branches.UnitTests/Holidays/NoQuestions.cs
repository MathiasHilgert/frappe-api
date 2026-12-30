using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Rosters;
using Frappe.Geo.Contracts;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Branches.UnitTests.Holidays;

/// <summary>A business that was asked of no holiday.</summary>
internal sealed class NoQuestions : IHolidayQuestions, IRosterRepository, ICurrentPrincipal
{
    public PrincipalKind Kind => PrincipalKind.User;

    public Actor Actor => throw new NotSupportedException();

    public string? SubjectId => null;

    public string? SessionId => null;

    public DateTimeOffset? ProvenAt => null;

    public TenantId? TenantId { get; } = new(Guid.CreateVersion7());

    public static AnswersOfADay Answers()
    {
        NoQuestions none = new();
        return new(none, none, none);
    }

    public static AnswersInForce InForce(IGeoFacade geo)
    {
        NoQuestions none = new();
        return new(none, none, new(geo), none);
    }

    public Task<int> HoldAsync(RosterId business, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<bool> HoldIfThereAsync(RosterId business, CancellationToken cancellationToken) => Task.FromResult(true);

    public Task<Roster> GetHeldAsync(RosterId business, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<int> CountAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public void Add(HolidayQuestion question) => throw new NotSupportedException();

    public Task<IReadOnlyList<HolidayQuestion>> ListFromAsync(DateOnly day, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<HolidayQuestion>>([]);

    public Task<IReadOnlyList<HolidayQuestion>> ListOfAsync(DateOnly day, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<HolidayQuestion>>([]);

    public Task<IReadOnlyList<HolidayQuestion>> ListAsync(
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    ) => Task.FromResult<IReadOnlyList<HolidayQuestion>>([]);

    public Task<IReadOnlyList<Holiday>> ListUnansweredAsync(
        BranchId branch,
        DateOnly from,
        CancellationToken cancellationToken
    ) => Task.FromResult<IReadOnlyList<Holiday>>([]);
}
