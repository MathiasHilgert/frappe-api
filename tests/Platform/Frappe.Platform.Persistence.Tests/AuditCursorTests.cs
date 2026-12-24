using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Persistence.Internal.Audit;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>A page leaves no entry, so what asks for one has to be given and cannot be made up.</summary>
public sealed class AuditCursorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly TenantId Tenant = new(Guid.CreateVersion7());
    private static readonly ActorReference Ana = new(Actor.PersonType, "ana");
    private static readonly AuditLogFilter Filter = new() { Kinds = [AuditEntryKind.Change], Action = "orders.close" };

    private readonly PersonalDataProtector _protector = Protector();

    [Test]
    public async Task Cursor_IsReadByWhoeverItWasGivenTo()
    {
        AuditCursor given = new(Place(), Now);

        var read = AuditCursor.Open(given.Close(Tenant, Ana, Filter, _protector), Tenant, Ana, Filter, _protector);

        await Assert.That(read).IsEqualTo(given);
    }

    [Test]
    public async Task Cursor_OfAnotherTenantPersonOrFilter_IsNone()
    {
        var text = new AuditCursor(Place(), Now).Close(Tenant, Ana, Filter, _protector);

        AuditCursor?[] read =
        [
            AuditCursor.Open(text, new(Guid.CreateVersion7()), Ana, Filter, _protector),
            AuditCursor.Open(text, Tenant, Ana with { Id = "eva" }, Filter, _protector),
            AuditCursor.Open(text, Tenant, Ana, Filter with { Action = "orders.open" }, _protector),
            AuditCursor.Open(text, Tenant, Ana, Filter with { Kinds = [AuditEntryKind.Denied] }, _protector),
            AuditCursor.Open(text, Tenant, Ana, Filter, Protector()),
        ];

        await Assert.That(read.OfType<AuditCursor>()).IsEmpty();
    }

    /// <summary>Whoever moved it, or gave it more time, would go on reading and leave nothing.</summary>
    [Test]
    public async Task Cursor_WithAnyCharacterChanged_IsNone()
    {
        var text = new AuditCursor(Place(), Now).Close(Tenant, Ana, Filter, _protector);

        for (var place = 0; place < text.Length; place++)
        {
            var changed = text[..place] + (text[place] == 'A' ? 'B' : 'A') + text[(place + 1)..];
            await Assert.That(AuditCursor.Open(changed, Tenant, Ana, Filter, _protector)).IsNull();
        }
    }

    [Test]
    [Arguments("")]
    [Arguments("AAAA")]
    [Arguments("not a cursor, whatever its length is, of base64 text!!")]
    public async Task TextThatIsNoCursor_IsNone(string text) =>
        await Assert.That(AuditCursor.Open(text, Tenant, Ana, Filter, _protector)).IsNull();

    [Test]
    [Arguments(59, true)]
    [Arguments(60, false)]
    public async Task Reading_IsOneForAnHour(int minutes, bool isOne) =>
        await Assert.That(new AuditCursor(Place(), Now).IsOfOneReading(Now.AddMinutes(minutes))).IsEqualTo(isOne);

    /// <summary>The database tells apart moments a millisecond does not.</summary>
    private static AuditPlace Place() => new(Now.AddMicroseconds(-1234567), Guid.CreateVersion7());

    private static PersonalDataProtector Protector() =>
        new(
            Options.Create(
                new PersonalDataOptions
                {
                    LookupKey = Convert.ToBase64String(
                        Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray()).ToArray()
                    ),
                }
            )
        );
}
