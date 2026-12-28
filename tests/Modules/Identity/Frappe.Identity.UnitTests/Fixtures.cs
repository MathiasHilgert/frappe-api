using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.UnitTests;

internal static class Fixtures
{
    public static readonly DateTimeOffset Noon = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    public static readonly IOptions<ConsoleOptions> Console = Options.Create(
        new ConsoleOptions { Address = new Uri("https://console.frappe.test/") }
    );

    public static readonly Registrant Martina = new(
        PersonName.Create("Martina").Value,
        FamilyName: null,
        Email.Create("martina@example.com").Value,
        Locale.Create("es-AR").Value,
        DocumentVersion.Create("t-1").Value,
        DocumentVersion.Create("p-1").Value
    );

    public static Registration Registration() =>
        Domain.Registrations.Registration.Start(
            RegistrationId.New(),
            Martina,
            new PasswordHash("$argon2id$hash"),
            Noon
        );
}
