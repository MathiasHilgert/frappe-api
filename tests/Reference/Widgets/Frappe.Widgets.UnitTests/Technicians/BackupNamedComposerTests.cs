using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;
using Frappe.Widgets.Application.Technicians.NameBackup;
using Frappe.Widgets.Domain.Technicians;
using Frappe.Widgets.Domain.Technicians.Events;

namespace Frappe.Widgets.UnitTests.Technicians;

/// <summary>The mail is written some time after somebody is named.</summary>
public sealed class BackupNamedComposerTests
{
    [Test]
    public async Task SomebodyElseNamedMeanwhile_IsToldOnce_AndTheOneBeforeIsNot()
    {
        var technician = Technician.Enroll(TechnicianId.New(), At("ana"), Locale.Create("en").Value);
        technician.NameBackup(At("leo"));
        technician.NameBackup(At("eva"));

        List<string> told = [];
        foreach (var named in technician.DomainEvents.OfType<BackupNamed>())
        {
            var mail = await new BackupNamedComposer(new Technicians(technician)).ComposeAsync(
                new BackupNamedNotificationPublisher().Map(named),
                CancellationToken.None
            );
            if (mail.Value is { To: EmailRecipient recipient })
                told.Add(recipient.Address);
        }

        await Assert.That(told).IsEquivalentTo(["eva@example.com"]);
    }

    private static ContactEmail At(string name) => ContactEmail.Create($"{name}@example.com").Value;

    private sealed class Technicians(Technician technician) : ITechnicianRepository
    {
        public Task<Technician?> GetAsync(TechnicianId id, CancellationToken cancellationToken) =>
            Task.FromResult<Technician?>(technician);

        public Task<Technician?> FindByEmailAsync(ContactEmail email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Add(Technician technician) => throw new NotSupportedException();
    }
}
