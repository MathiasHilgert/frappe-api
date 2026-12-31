using Frappe.Hosting.Defaults;
using Frappe.Hosting.Modules;
using Frappe.Platform.Modules;

// The Clock role: the clock triggers of jobs. It maps no endpoint and consumes no message.
await HealthProbe.RunIfRequestedAsync(args);
if (await HostArguments.AnswerAsync(args, HostRole.Jobs, FrappeModules.All) is { } answered)
    return answered;

// It also carries what whoever runs the platform does by hand: the command runs, and the process ends without starting.
var isCommand = OperatorCommands.IsRequested(args);
var builder = WebApplication.CreateBuilder(isCommand ? [] : args);
builder.AddFrappeDefaults(HostRole.Jobs);
if (isCommand)
    OperatorCommands.KeepLogsApart(builder.Logging);

builder.AddModules(FrappeModules.All);

// Disposed at the end, which is when what it logged leaves the process.
await using var app = builder.Build();
if (isCommand)
    return await OperatorCommands.RunAsync(app, args, CancellationToken.None);

await app.RunUntilStoppedAsync();
return 0;
