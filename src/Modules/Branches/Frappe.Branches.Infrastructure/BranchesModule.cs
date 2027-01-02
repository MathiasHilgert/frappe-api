using Frappe.Branches.Application.Attention;
using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Descriptions;
using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Options;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Profiles;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Application.Stops;
using Frappe.Branches.Infrastructure.Persistence;
using Frappe.Branches.Infrastructure.Persistence.Branches;
using Frappe.Branches.Infrastructure.Persistence.Holidays;
using Frappe.Branches.Infrastructure.Persistence.Options;
using Frappe.Branches.Infrastructure.Translations;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Branches.Infrastructure;

/// <summary>The places where a business serves: what each one is, where, when it is open and how it lives.</summary>
public sealed class BranchesModule : IModule
{
    public string Name => "branches";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<BranchesDbContext>().LinksToConsole();
        module.Services.TryAddScoped<IBranchReader, BranchReader>();
        module.Services.TryAddScoped<IBranchOptions, BranchOptions>();
        module.Services.TryAddScoped<BranchCatalogue>();
        module.Services.TryAddScoped<BranchPresenter>();
        module.Services.TryAddScoped<BranchPlaces>();
        module.Services.TryAddScoped<HeldProfiles>();
        module.Services.TryAddScoped<HeldSchedules>();
        module.Services.TryAddScoped<ScheduleGroups>();
        module.Services.TryAddScoped<LiveChanges>();
        module.Services.TryAddScoped<ClosingReasons>();
        module.Services.TryAddScoped<BranchDays>();
        module.Services.TryAddScoped<BranchCapacity>();
        module.Services.TryAddScoped<StopPlaces>();
        module.Services.TryAddScoped<DayMoments>();
        module.Services.TryAddScoped<IHolidayQuestions, HolidayQuestions>();
        module.Services.TryAddScoped<HolidaysOfPlaces>();
        module.Services.TryAddScoped<PendingHolidays>();
        module.Services.TryAddScoped<AnswersOfADay>();
        module.Services.TryAddScoped<AnswersInForce>();
        module.Services.TryAddScoped<BranchWatch>();
        module.Services.TryAddScoped<DescriptionTranslator>();
        module.Services.TryAddScoped<BranchMails>();
        module.Services.TryAddSingleton<IConsoleLinks, ConsoleLinks>();
        module.Services.TryAddSingleton<ITextContext, TextContext>();
    }
}
