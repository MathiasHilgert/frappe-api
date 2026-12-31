using Frappe.Hosting.Defaults;
using Frappe.Hosting.Modules;
using Frappe.Platform.Modules;

// The Messages role: subscribers, the outbox relays and the dead-letter forwarder. It maps no endpoint.
await HealthProbe.RunIfRequestedAsync(args);
if (await HostArguments.AnswerAsync(args, HostRole.Worker, FrappeModules.All) is { } answered)
    return answered;

var builder = WebApplication.CreateBuilder(args);
builder.AddFrappeDefaults(HostRole.Worker);
builder.AddModules(FrappeModules.All);

var app = builder.Build();
await app.RunUntilStoppedAsync();
return 0;
