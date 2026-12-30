using Frappe.Hosting.Defaults;
using Frappe.Hosting.Modules;
using Frappe.Platform.Modules;

// The HTTP role: endpoints and webhooks. It writes to outboxes and never talks to NATS.
await HealthProbe.RunIfRequestedAsync(args);
if (await HostArguments.AnswerAsync(args, HostRole.Api, FrappeModules.All) is { } answered)
    return answered;

var builder = WebApplication.CreateBuilder(args);
builder.AddFrappeDefaults(HostRole.Api);
builder.AddModules(FrappeModules.All);

var app = builder.Build();
app.MapFrappe();
await app.RunUntilStoppedAsync();
return 0;
