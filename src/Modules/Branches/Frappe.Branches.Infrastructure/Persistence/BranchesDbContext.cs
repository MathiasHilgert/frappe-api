using Frappe.Branches.Domain.Attention;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles;
using Frappe.Branches.Domain.Rosters;
using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence;

internal sealed class BranchesDbContext(DbContextOptions<BranchesDbContext> options)
    : ModuleDbContext(options, schema: "branches")
{
    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<BranchProfile> Profiles => Set<BranchProfile>();

    public DbSet<Schedule> Schedules => Set<Schedule>();

    public DbSet<BranchAttention> Attention => Set<BranchAttention>();

    public DbSet<HolidayQuestion> HolidayQuestions => Set<HolidayQuestion>();

    public DbSet<Roster> Rosters => Set<Roster>();

    public DbSet<BranchType> Types => Set<BranchType>();

    public DbSet<TagGroup> TagGroups => Set<TagGroup>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<DayMoment> Moments => Set<DayMoment>();

    public DbSet<ClosingReason> Reasons => Set<ClosingReason>();
}
