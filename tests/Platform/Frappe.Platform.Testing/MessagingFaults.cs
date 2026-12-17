using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging.Nats.Internal;

namespace Frappe.Platform.Testing;

/// <summary>
/// The two crashes that leave the database and the stream disagreeing, armed for one tenant's messages so tests
/// that share the app do not trip each other's faults.
/// </summary>
public sealed class MessagingFaults
{
    private readonly RuntimeFaults _faults;

    internal MessagingFaults(RuntimeFaults faults) => _faults = faults;

    /// <summary>The relay dies after the stream acknowledged a message and before its outbox row is marked.</summary>
    public void CrashRelayAfterStreamAck(TenantId tenant, int times = 1) =>
        _faults.Arm(FaultPoint.RelayAfterStreamAck, tenant.ToString(), times);

    /// <summary>A consumer dies after its unit of work committed and before the message is acknowledged.</summary>
    public void CrashConsumerAfterCommit(TenantId tenant, int times = 1) =>
        _faults.Arm(FaultPoint.ConsumerAfterCommit, tenant.ToString(), times);

    /// <summary>
    /// A consumer stops after its unit of work committed and before the message is acknowledged, and stays there
    /// until <see cref="ReleaseConsumer"/>: a message in flight while the host shuts down.
    /// </summary>
    public void HoldConsumerAfterCommit(TenantId tenant) =>
        _faults.Hold(FaultPoint.ConsumerAfterCommit, tenant.ToString());

    /// <summary>Completes once a consumer is waiting where <see cref="HoldConsumerAfterCommit"/> put it.</summary>
    public Task ConsumerHeld(TenantId tenant) => _faults.Reached(FaultPoint.ConsumerAfterCommit, tenant.ToString());

    public void ReleaseConsumer(TenantId tenant) => _faults.Release(FaultPoint.ConsumerAfterCommit, tenant.ToString());

    public int RelayCrashes(TenantId tenant) => _faults.Fired(FaultPoint.RelayAfterStreamAck, tenant.ToString());

    public int ConsumerCrashes(TenantId tenant) => _faults.Fired(FaultPoint.ConsumerAfterCommit, tenant.ToString());
}
