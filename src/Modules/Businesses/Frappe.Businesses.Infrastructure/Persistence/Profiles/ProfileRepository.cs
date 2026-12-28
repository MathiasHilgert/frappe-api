using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.Infrastructure.Persistence.Profiles;

/// <summary>Keeps the card with the profile, so one is never saved without the other.</summary>
internal sealed class ProfileRepository(BusinessesDbContext context) : IProfileRepository
{
    public void Add(Profile profile)
    {
        context.Profiles.Add(profile);
        context.Cards.Add(BusinessCard.Of(profile));
    }
}
