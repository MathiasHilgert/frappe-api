using System.Net;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Messaging;
using Frappe.Platform.Messaging.Nats;
using Frappe.Platform.Notifications;
using Frappe.Widgets.Application.Widgets.NotifyCalibrated;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>From a request to an inbox, over the real outbox, stream and mail server.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class NotificationTests(WidgetsApp app)
{
    private const string Subject = "frappe.widgets._internal.notification.widget_calibrated";

    [Test]
    [Arguments("es-AR", "Sprocket está calibrado", "El widget Sprocket ya está calibrado y listo para usar.")]
    [Arguments("en", "Sprocket is calibrated", "The widget Sprocket is calibrated and ready to use.")]
    public async Task CalibrationRequestedOverHttp_EndsInAnEmail_InTheLanguageOfWhoAskedForIt(
        string language,
        string subject,
        string text
    )
    {
        var (tenant, widget, contact) = await ArrangeAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("D"));

        using var accepted = await client.PostAsync(
            new Uri($"widgets/{widget.Value}/calibrations", UriKind.Relative),
            content: null
        );

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await WaitForEmailAsync(contact);
        await Assert
            .That(await app.Mailbox.ReadAsync(contact.Address))
            .IsEquivalentTo([new DeliveredEmail("no-reply@frappe.test", subject, text)]);
    }

    [Test]
    public async Task CrashAfterTheProviderTookIt_SendsAgain_AndDeliversOnce()
    {
        var (tenant, widget, contact) = await ArrangeAsync();
        app.ChannelCrashes.CrashNext(contact);
        var envelope = Envelope(tenant);

        await app.Broker.PublishAsync(new WidgetCalibratedNotification(widget.Value), envelope);

        await WaitForInboxAsync(envelope.Id);
        await Assert.That(app.ChannelCrashes.Attempts(contact)).IsEqualTo(2);
        await Assert.That((await app.Mailbox.ReadAsync(contact.Address)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task NobodyToTell_IsHandledWithoutSending()
    {
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        var envelope = Envelope(tenant);

        await app.Broker.PublishAsync(new WidgetCalibratedNotification(widget.Value), envelope);

        await WaitForInboxAsync(envelope.Id);
        await Assert.That(await app.Broker.DeadLettersAsync("widgets", tenant)).IsEmpty();
    }

    [Test]
    public async Task AddressTheProviderRefuses_IsDeadLetteredAtOnce_WithoutNamingIt()
    {
        var (tenant, widget, _) = await ArrangeAsync("broken address@frappe.test");

        await app.Broker.PublishAsync(new WidgetCalibratedNotification(widget.Value), Envelope(tenant));

        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("widgets", tenant)).Count == 1,
            "the notification is dead-lettered"
        );
        var letter = (await app.Broker.DeadLettersAsync("widgets", tenant))[0];
        await Assert.That(letter.Headers[DeadLetterHeaders.ErrorCode]).IsEqualTo(NotificationErrors.RejectedCode);
        await Assert.That(letter.Headers[DeadLetterHeaders.Deliveries]).IsEqualTo("1");
        await Assert.That(letter.Payload + string.Join(' ', letter.Headers.Values)).DoesNotContain("broken");
    }

    [Test]
    public async Task NotificationOlderThanTheProvidersMemory_IsNeverSent()
    {
        var (tenant, widget, contact) = await ArrangeAsync();
        var old = Envelope(tenant) with { Time = TimeProvider.System.GetUtcNow().AddHours(-25) };

        await app.Broker.PublishAsync(new WidgetCalibratedNotification(widget.Value), old);

        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("widgets", tenant)).Count == 1,
            "the notification is dead-lettered"
        );
        await Assert.That(app.ChannelCrashes.Attempts(contact)).IsEqualTo(0);
    }

    private static MessageEnvelope Envelope(TenantId tenant) =>
        new()
        {
            Id = Guid.CreateVersion7().ToString("D"),
            Source = "frappe.widgets",
            Type = Subject,
            Time = TimeProvider.System.GetUtcNow(),
            TenantId = tenant,
            CorrelationId = Guid.CreateVersion7().ToString("N"),
        };

    private async Task<(TenantId Tenant, WidgetId Widget, EmailRecipient Contact)> ArrangeAsync(string? address = null)
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var widget = await client.AssembleAsync();
        var contact = ContactEmail.Create(address ?? $"ana-{tenant}@frappe.test").Value;
        var assigned = await client.ChangeWidgetAsync(widget, found => found.AssignContact(contact));
        return assigned.Status == TriggerStatus.Succeeded
            ? (tenant, widget, new EmailRecipient(contact.Value))
            : throw new InvalidOperationException($"Assigning the contact ended as {assigned.Status}.");
    }

    private Task WaitForEmailAsync(EmailRecipient contact) =>
        FrappeApp.WaitUntilAsync(
            async () => (await app.Mailbox.ReadAsync(contact.Address)).Count > 0,
            "the email is delivered"
        );

    private Task WaitForInboxAsync(string messageId) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM widgets.inbox_messages WHERE message_id = '{messageId}'"
                ) == 1,
            $"message {messageId} is handled"
        );
}
