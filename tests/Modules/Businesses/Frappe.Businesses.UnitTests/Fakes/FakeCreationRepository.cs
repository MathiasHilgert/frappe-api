using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Creations;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.UnitTests.Fakes;

internal sealed class FakeCreationRepository : ICreationRepository
{
    /// <summary>What there is once the turn comes.</summary>
    public CreationsSoFar Before { get; set; } = new(Made: null, PrimaryOf: 0);

    public int Limit { get; set; } = CreationLimit.Default;

    public List<CreationRequest> Kept { get; } = [];

    private bool IsHeld { get; set; }

    public ValueTask<Result<Guid>> FindOrNewAsync(PersonId person, string key, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The platform asks it before the handler runs.");

    public Task<int> HoldAsync(PersonId person, CancellationToken cancellationToken)
    {
        IsHeld = true;
        return Task.FromResult(Limit);
    }

    public Task<CreationsSoFar> ReadAsync(PersonId person, string key, CancellationToken cancellationToken) =>
        IsHeld
            ? Task.FromResult(Before)
            : throw new InvalidOperationException("What somebody has is read once their row is held.");

    public void Keep(CreationRequest request) => Kept.Add(request);

    public Task<CreationLimit> HoldLimitAsync(PersonId person, CancellationToken cancellationToken) =>
        throw new NotSupportedException("It is asked to the database.");
}
