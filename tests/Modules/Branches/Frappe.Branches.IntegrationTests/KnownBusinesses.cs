using System.Collections.Concurrent;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.IntegrationTests;

/// <summary>
/// What the module Businesses would tell of each business. One that nobody spoke of is open and has a telephone.
/// </summary>
internal sealed class KnownBusinesses
{
    public static readonly BusinessContact Reached = new("+5491155550000", null, null, null, null, null, null, null);

    public static readonly BusinessFacts Usual = new(
        IsActive: true,
        "La Esquina",
        "es-AR",
        ["restaurant"],
        Description: null,
        Reached
    );

    private readonly ConcurrentDictionary<Guid, BusinessFacts> _said = new();
    private readonly ConcurrentDictionary<Guid, IReadOnlyList<Guid>> _owners = new();

    public BusinessFacts Of(TenantId business) => _said.GetValueOrDefault(business.Value, Usual);

    public void Owned(TenantId business, params Guid[] owners) => _owners[business.Value] = owners;

    public void Say(TenantId business, BusinessFacts facts) => _said[business.Value] = facts;

    /// <summary>Answers of the business of the work, as the real one does.</summary>
    internal sealed class Facade(KnownBusinesses businesses, ICurrentPrincipal caller) : IBusinessesFacade
    {
        public ValueTask<Result<BusinessFacts>> GetAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(Result.Of(businesses.Of(caller.TenantId!.Value)));

        public ValueTask<Result<IReadOnlyList<Guid>>> ListOwnersAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(Result.Of(businesses._owners.GetValueOrDefault(caller.TenantId!.Value.Value, [])));

        public ValueTask<Result<ReadOnlyMemory<byte>?>> GetMailLogoAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(Result.Of<ReadOnlyMemory<byte>?>(null));
    }
}
