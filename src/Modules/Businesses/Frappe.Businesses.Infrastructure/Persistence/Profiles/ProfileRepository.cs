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
            || entry.Property(one => one.LogoSmallUrl).IsModified
        )
        {
            context.Cards.Update(BusinessCard.Of(profile));
        }
    }

    // Whoever changes the logo holds the profile, so nobody else is writing it.
    public async Task KeepMailLogoAsync(BusinessId id, byte[]? png, CancellationToken cancellationToken)
    {
        var kept = await context.MailLogos.SingleOrDefaultAsync(logo => logo.BusinessId == id, cancellationToken);
        if (kept is not null && png is not null)
            kept.Become(png);
        else if (kept is not null)
            context.MailLogos.Remove(kept);
        else if (png is not null)
            context.MailLogos.Add(new MailLogo(id, png));
    }
}
