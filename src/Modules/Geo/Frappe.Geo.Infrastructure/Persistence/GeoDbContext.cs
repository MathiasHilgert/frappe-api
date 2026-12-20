using Frappe.Geo.Domain.Addresses;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Currencies;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Holidays;
using Frappe.Geo.Domain.Languages;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence;

internal sealed class GeoDbContext(DbContextOptions<GeoDbContext> options) : ModuleDbContext(options, schema: "geo")
{
    public DbSet<Country> Countries => Set<Country>();

    public DbSet<DivisionKind> DivisionKinds => Set<DivisionKind>();

    public DbSet<CountryTimeZone> CountryTimeZones => Set<CountryTimeZone>();

    public DbSet<CountryCurrency> CountryCurrencies => Set<CountryCurrency>();

    public DbSet<Currency> Currencies => Set<Currency>();

    public DbSet<Language> Languages => Set<Language>();

    public DbSet<Division> Divisions => Set<Division>();

    public DbSet<Locality> Localities => Set<Locality>();

    public DbSet<HolidayCategory> HolidayCategories => Set<HolidayCategory>();

    public DbSet<HolidayCalendar> HolidayCalendars => Set<HolidayCalendar>();

    public DbSet<Holiday> Holidays => Set<Holiday>();

    public DbSet<AddressUsage> AddressUsage => Set<AddressUsage>();
}
