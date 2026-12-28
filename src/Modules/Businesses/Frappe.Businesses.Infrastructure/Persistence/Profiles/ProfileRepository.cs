using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Profiles;

/// <summary>Keeps the card with the profile, so one is never saved without the other.</summary>
internal sealed class ProfileRepository(BusinessesDbContext context) : IProfileRepository
{
    public void Add(Profile profile)
    {
        context.Profiles.Add(profile);
        context.Cards.Add(BusinessCard.Of(profile));
    }

    public Task<Profile?> HoldAsync(BusinessId id, CancellationToken cancellationToken) =>
        context
            .Profiles.FromSql($"SELECT * FROM businesses.profiles WHERE id = {id.Value} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    public void KeepCard(Profile profile)
    {
        var entry = context.Entry(profile);
        if (
            entry.Property(one => one.Name).IsModified
            || entry.Property(one => one.MainType).IsModified
            || entry.Property(one => one.Language).IsModified
        )
        {
            context.Cards.Update(BusinessCard.Of(profile));
        }
    }
}
